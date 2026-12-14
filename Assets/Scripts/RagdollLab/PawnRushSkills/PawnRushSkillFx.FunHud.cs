using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// Pawn Rush's first fun test (12-05, builder 4; knobs in PawnRushFunHud.cs): the effects' side of its screen parts, called
    /// by PawnRushFunHudView on every PC - the "?" and the "쿵!" as the 4판's speech bubble (SayBubble, the look of S4Say and
    /// of the strongman's "?"), and the incoming arrow's short tick (the presentation's own Tick clip, a 2D sound: this PC
    /// only). Nothing new on the wire.
    /// </summary>
    public partial class PawnRushSkillFx
    {
        /// <summary>A speech bubble with <paramref name="word"/> over <paramref name="who"/> for <paramref name="life"/> s.</summary>
        public void FunSay(RagdollPawn who, string word, float life)
        {
            if (who == null || string.IsNullOrEmpty(word) || font == null || kit == null) return;
            SayBubble(who, word, Mathf.Max(0.3f, life));
        }

        /// <summary>The incoming arrow's tick: two short high ticks, heard here only.</summary>
        public void FunTick(float level)
        {
            if (level <= 0f) return;
            UltClip(UltClipId.Tick, level, 2.4f);
            UltClip(UltClipId.Tick, level * 0.85f, 2.9f, 0.09f);
        }
    }
}
