using System;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// The knobs of the pawn's 첫 두걸음 (171; RagdollPawn.SetFourJY.cs UpdateStepsDiag, the knobs' own code in
    /// RagdollPawn.PawnStepFeel.cs). 12-05, JY after the team played the R965 skills: "폰만 작은 이동기가 있고 나머진
    /// 답답했고, 그마저도 폰은 이전 버전에 비해 답답해졌어". Before R965 a press went 1.5 m at 7.5 m/s and the speed stayed on
    /// the body when it ended (EndDash); now a 0.1 s crouch holds the keys still (HoldStill), 3 m go in 0.35 s, and the end
    /// stops the body dead on the floor (HaltDash) - no jump in the crouch or the steps.
    ///
    /// Every default plays the steps exactly as origin/main (ddd4af96) does: a negative number reads the skill's own
    /// number in PawnRushSkillParams, Carry 0 stops dead, the switches are off. Static numbers, not serialized fields, so no
    /// prefab or scene keeps an old copy of them (a changed C# default never reaches a saved one). Set them from code, with
    /// <see cref="Use"/>, or start the game with "-pawnStep now|mid|old" (Boot below; the log says what it took).
    ///
    /// Online: the host runs every piece's skills (the clients' pawns are puppets), so the host's numbers are the ones
    /// played; nothing new goes on the wire. A client's own only time the two stamps and taps of the steps' picture.
    ///
    /// The rule kept (JY 11-26, "너무 이동을 도와줄법한 스킬은 있어선 안됨"; no speed buff that makes a jump longer): whatever
    /// the knobs, a jump or a dive pressed while the steps' speed is still on the body takes off no faster across than
    /// <see cref="JumpCutSpeed"/> (the sprint's top, 3.6 m/s, by default) - the same as a sprint jump (about 2.5 m) - and
    /// the speed kept leaves the floor no faster than that either (AirGrace).
    /// </summary>
    public static class PawnStepFeel
    {
        public enum Feel { Now, Mid, Old }

        /// <summary>The crouch before the steps (s). Below 0: PawnRushSkillParams.jyStepCrouch (0.1).</summary>
        public static float Crouch = -1f;
        /// <summary>The crouch holds the move, jump and sprint keys still (HoldStill), as origin/main. Off: the pawn runs on
        /// through the crouch (the jump still waits for the steps).</summary>
        public static bool CrouchHoldsKeys = true;
        /// <summary>How far the steps go (m). 0 or below: jyStepDist (3).</summary>
        public static float Distance = -1f;
        /// <summary>How long the steps take (s); the speed is Distance / Seconds. 0 or below: jyStepTime (0.35).</summary>
        public static float Seconds = -1f;
        /// <summary>An enemy met straight on is pushed at this (m/s). Below 0: PawnRushSkillParams.pawnFrontPush (3.5).</summary>
        public static float Push = -1f;

        /// <summary>The share of the steps' speed left on the body when they end (0..1). 0: it stands where they took it
        /// (origin/main, HaltDash); 1: all of it (before R965, EndDash). Only when they end on the floor (in the air it
        /// stops as now), not on a wall, not after pushing an enemy. What is over the run's top then comes off by the body's
        /// own rule: 4 m/s² (RagdollTuning overspeedDecay) holding the way it goes, 29 m/s² with no key (stopDeceleration),
        /// 22 m/s² turning away (acceleration) - plus <see cref="CarryShed"/>.</summary>
        public static float Carry = 0f;
        /// <summary>More off the speed kept, while it is over the run's top (m/s², on top of the body's own 4). 0: the
        /// body's own rule only.</summary>
        public static float CarryShed = 0f;
        /// <summary>The sprint the pawn had when it pressed is back when the steps end (the crouch and the steps let go of
        /// the sprint key: without this it comes back from the run, 2.5 m/s, over 0.25 s). Off: as origin/main.</summary>
        public static bool KeepSprint = false;

        /// <summary>A jump in the steps cuts them short and goes (no faster across than JumpCutSpeed). Off: no jump until
        /// they end, as origin/main. The crouch never takes one (it is over in a moment). A jump right after the steps
        /// was always free; with Carry on, it takes off no faster than JumpCutSpeed.</summary>
        public static bool JumpCuts = false;
        /// <summary>The most speed across that a jump (or a dive) takes off with while the steps' speed is on the body
        /// (m/s). 0 or below: the sprint's top (RagdollTuning sprintSpeed 3.6; more on a speed lane), the same as a sprint
        /// jump. Over it a jump off the steps goes farther than a sprint jump (2.5 m), which the courses are not built for.</summary>
        public static float JumpCutSpeed = 0f;
        /// <summary>Off the floor longer than this (s) in the steps, a jump no longer cuts them (it would be a jump from
        /// past the edge: 8.6 m/s x 0.04 s = 0.34 m, under the 0.43 m a sprint's own coyote time carries); after them the
        /// speed kept comes down to JumpCutSpeed at once (it never crosses a gap on it).</summary>
        public static float AirGrace = 0.04f;

        /// <summary>The numbers in play now (the last <see cref="Use"/>; Now when nobody called it).</summary>
        public static Feel Current { get; private set; } = Feel.Now;

        /// <summary>One of the three sets: Now (origin/main), Mid, Old (the reasons and the numbers checked against the
        /// courses: the hand-over note pawnstep.md, "값 묶음").</summary>
        public static void Use(Feel feel)
        {
            Current = feel;
            switch (feel)
            {
                case Feel.Old:
                    // Before R965's feel: a short quick step, no crouch, the speed left on (7.5 m/s), the sprint kept;
                    // but a jump off it no faster than a sprint jump (before R965 it was not: about 4 m).
                    Crouch = 0f;
                    CrouchHoldsKeys = false;
                    Distance = 1.5f;
                    Seconds = 0.2f;
                    Push = -1f;
                    Carry = 1f;
                    CarryShed = 0f;
                    KeepSprint = true;
                    JumpCuts = true;
                    JumpCutSpeed = 0f;
                    break;
                case Feel.Mid:
                    // Today's 3 m and its look, without the dead stop: a shorter crouch that lets the run go on, 60% of the
                    // speed left (5.1 m/s, back to the sprint in about 0.4 s), the sprint kept, a jump cuts it.
                    Crouch = 0.05f;
                    CrouchHoldsKeys = false;
                    Distance = -1f;
                    Seconds = -1f;
                    Push = -1f;
                    Carry = 0.6f;
                    CarryShed = 0f;
                    KeepSprint = true;
                    JumpCuts = true;
                    JumpCutSpeed = 0f;
                    break;
                default:
                    Crouch = -1f;
                    CrouchHoldsKeys = true;
                    Distance = -1f;
                    Seconds = -1f;
                    Push = -1f;
                    Carry = 0f;
                    CarryShed = 0f;
                    KeepSprint = false;
                    JumpCuts = false;
                    JumpCutSpeed = 0f;
                    break;
            }
            AirGrace = 0.04f;
        }

        /// <summary>Everything as origin/main plays it.</summary>
        public static bool Plain =>
            Crouch < 0f && CrouchHoldsKeys && Distance <= 0f && Seconds <= 0f && Push < 0f
            && Carry <= 0f && !KeepSprint && !JumpCuts;

        public static float CrouchOf(PawnRushSkillParams s) => Crouch >= 0f ? Crouch : s != null ? s.jyStepCrouch : 0.1f;
        public static float DistanceOf(PawnRushSkillParams s) => Distance > 0f ? Distance : s != null ? s.jyStepDist : 3f;
        public static float SecondsOf(PawnRushSkillParams s) => Seconds > 0f ? Seconds : s != null ? s.jyStepTime : 0.35f;
        public static float PushOf(PawnRushSkillParams s) => Push >= 0f ? Push : s != null ? s.pawnFrontPush : 3.5f;

        public static string Describe() =>
            $"{Current}: crouch {(Crouch >= 0f ? Crouch.ToString("0.##") + " s" : "param")} (keys {(CrouchHoldsKeys ? "held" : "free")}), "
            + $"{(Distance > 0f ? Distance.ToString("0.##") + " m" : "param m")} in {(Seconds > 0f ? Seconds.ToString("0.##") + " s" : "param s")}, "
            + $"push {(Push >= 0f ? Push.ToString("0.##") : "param")}, carry {Carry:0.##} (+{CarryShed:0.#} m/s²), "
            + $"sprint kept {KeepSprint}, jump cuts {JumpCuts}, jump across ≤ {(JumpCutSpeed > 0f ? JumpCutSpeed.ToString("0.##") : "sprint top")}";

        /// <summary>"-pawnStep now|mid|old" on the command line (a build's launch options; every PC may have it, the
        /// host's is the one played). Without it nothing changes.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
            if (!ChessFight.Network.TestSwitch.Allowed(Debug.isDebugBuild)) return;   // R1183: test builds only
            string[] args;
            try { args = BuildKind.TestArguments; }
            catch (Exception) { return; }
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (!string.Equals(args[i], "-pawnStep", StringComparison.OrdinalIgnoreCase)) continue;
                string v = args[i + 1].Trim().ToLowerInvariant();
                Feel? feel = v == "now" ? Feel.Now : v == "mid" ? Feel.Mid : v == "old" ? Feel.Old : (Feel?)null;
                if (feel == null)
                {
                    Debug.LogWarning($"[PawnStepFeel] -pawnStep {args[i + 1]}: now, mid or old - kept {Describe()}");
                    return;
                }
                Use(feel.Value);
                Debug.Log($"[PawnStepFeel] -pawnStep {v}: {Describe()}");
                return;
            }
        }
    }
}
