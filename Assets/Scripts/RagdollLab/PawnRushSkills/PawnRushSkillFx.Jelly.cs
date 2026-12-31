using ChessFight.Network;
using ChessFight.Gameplay;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>What 팀원 방해 막기's 말랑하게 needs of this one: its sound, and its moulds in good time (JellyBody draws it).</summary>
    public partial class PawnRushSkillFx
    {
        float jellyLooked;

        /// <summary>Update. Once a second: a mould for everybody there is, on another thread, so that none is still to be made as the
        /// first one strikes. (Only the host knows who wears the shield.)</summary>
        void JellyReady()
        {
            if (!PawnRushPlus.On || Time.time < jellyLooked) return;
            jellyLooked = Time.time + 1f;
            foreach (var p in RagdollPawn.All) if (p != null && p.skin != null) JellyBody.Ready(p.skin);
        }

        void JellySay(SkillFxEvent e, float lvl)
        {
        }
    }
}
