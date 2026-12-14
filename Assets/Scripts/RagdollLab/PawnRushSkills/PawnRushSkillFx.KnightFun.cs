using UnityEngine;
using Kit = ChessFight.RagdollLab.SkillInkKit;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// The knight's part of the 12-05 fun test on every screen (RagdollPawn.KnightFun.cs is the host's side).
    ///
    ///   S3Kick 0 with a size: 143's wind-up, "푸르릉" - the nose puffs steam twice (at the start and halfway through the
    ///   wind-up, which is the size in seconds), a snort's breath and a low lip flutter. Without a size (the switch off, or
    ///   the set 3판's own kick) the hip bob is drawn as before.
    /// </summary>
    public partial class PawnRushSkillFx
    {
        void KnightSnortFx(SkillFxEvent e, float lvl)
        {
            var by = e.by;
            if (by == null || kit == null) return;
            float windup = Mathf.Clamp(e.size, 0.1f, 2f);
            Snort(by);
            JyWord("푸르릉", DrawnHead(by) + Vector3.up * 0.45f, JyWordWhite, by);
            UltClip(UltClipId.Wind, 0.55f * lvl, 2.2f);          // (the breath out through the nose)
            UltClip(UltClipId.Wah, 0.3f * lvl, 0.55f, 0.07f);    // (the lips fluttering: "르릉")
            bool second = false;
            kit.Run(windup, (fx, d) =>
            {
                if (by == null) return false;
                if (!second && fx.age >= windup * 0.5f)
                {
                    // The second puff, a little higher: the head tossed.
                    second = true;
                    Snort(by);
                    UltClip(UltClipId.Wind, 0.4f * lvl, 2.5f);
                    kit.AddSquash(by, Kit.SquashKind.Spring);
                }
                return true;
            });
        }
    }
}
