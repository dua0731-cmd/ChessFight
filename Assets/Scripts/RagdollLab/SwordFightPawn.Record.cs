using System;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// R1125 (2026-12-20, the user: "소드 파이트도 기록 남게 만들어"): what the Sword Fight play record
    /// (RagdollLabSteam/SwordFightPlayRecord.cs) hears from a fighter. Raised where the fighter is simulated only (the host
    /// online, this PC offline): every input it is given - a player's own, a remote player's from its packet, a bot brain's -
    /// as it came, before the countdown's lock and the skills' filter. Nothing in the game reads it.
    /// </summary>
    public sealed partial class SwordFightPawn
    {
        /// <summary>The fighter and the input it was given (SetInput's first line after its authority check).</summary>
        public static event Action<SwordFightPawn, PawnInput> InputGiven;
    }
}
