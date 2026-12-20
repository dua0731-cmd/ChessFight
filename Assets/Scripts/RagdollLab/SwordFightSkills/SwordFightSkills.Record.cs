using System;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// R1125 (2026-12-20, the user: "소드 파이트도 기록 남게 만들어"): the skill keys for the Sword Fight play record
    /// (RagdollLabSteam/SwordFightPlayRecord.cs) - F, E, the right click that calls an aim off, Q - each as it is pressed on
    /// the PC that runs the piece (the host's own keys, a remote player's from its packet, a bot brain's), whether the skill
    /// then starts or not (on cooldown, knocked down: the record's skill stage column shows what came of it). A client's
    /// copy of a piece (NetPuppet) is never pressed. Nothing in the game reads it.
    /// </summary>
    public partial class SwordFightSkills
    {
        /// <summary>The keys <see cref="KeyGiven"/> carries.</summary>
        public const int KeyF = 0, KeyE = 1, KeyCancel = 2, KeyUlt = 3;

        /// <summary>A skill key pressed on this piece (<see cref="KeyF"/> .. <see cref="KeyUlt"/>).</summary>
        public static event Action<SwordFightSkills, int> KeyGiven;

        void RaiseKey(int key)
        {
            if (!NetPuppet) KeyGiven?.Invoke(this, key);
        }
    }
}
