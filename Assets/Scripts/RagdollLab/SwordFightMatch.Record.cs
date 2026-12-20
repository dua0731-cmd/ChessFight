using ChessFight.Network;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// R1125 (2026-12-20, the user: "소드 파이트도 기록 남게 만들어"): what the Sword Fight play record
    /// (RagdollLabSteam/SwordFightPlayRecord.cs) reads of the match - the match playing now, its game and the state every
    /// screen draws (the phase, the score, the fall log, each fighter's piece, hurt meter and ultimate: the host's own
    /// rules on the host, the host's word on a client). Read only.
    /// </summary>
    public sealed partial class SwordFightMatch
    {
        /// <summary>The Sword Fight match in the scene now (not the skill test scene's HUD); null with none.</summary>
        public static SwordFightMatch Playing { get; private set; }

        public SwordFightGame Game => game;

        /// <summary>The match as this PC's screen has it (SwordMatchState: the host's rules, or a client's last word).</summary>
        public SwordMatchState View => view;
    }
}
