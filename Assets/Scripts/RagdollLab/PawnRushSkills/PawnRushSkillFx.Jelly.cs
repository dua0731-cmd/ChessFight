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
            JellyHeard();
            if (!PawnRushPlus.On || Time.time < jellyLooked) return;
            jellyLooked = Time.time + 1f;
            foreach (var p in RagdollPawn.All) if (p != null && p.skin != null) JellyBody.Ready(p.skin);
        }

        // "챱" (dy, 01-01: "소리도 챱 거리는 소리엿으면 좋겟는데"), for now: laid together from recordings the game already has, wet
        // meat and wet planks, none made by a computer's voice. As it strikes, as it slaps down, and as more of it comes down after that.
        static readonly string[] JellyClips = { "JellySfx/JeHit", "JellySfx/JeFloor", "JellySfx/JeSlap0", "JellySfx/JeSlap1", "JellySfx/JeSlap2" };
        const float JellyLoud = 0.4f;
        int jellySlap;

        /// <summary>Update: what every lump of jelly has to be heard of since the last frame (JellyBody.Slaps).</summary>
        void JellyHeard()
        {
            while (JellyBody.Slaps.Count > 0)
            {
                var (at, what, loud) = JellyBody.Slaps.Dequeue();
                QbPlay(JellyClips[what < 2 ? what : 2 + jellySlap++ % 3], JellyLoud * loud * S3Heard(at), 1f, 0f);
            }
        }
    }
}
