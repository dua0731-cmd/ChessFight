using System.Collections.Generic;
using ChessFight.PawnRush;
using UnityEngine;

namespace ChessFight.RagdollLab.Net
{
    // R1052 (the 12-09 build test, Docs/Network/BUILD_TEST_2026-12-09.md §5-3: in every Pawn Rush round every PC stopped
    // 0.13 - 0.32 s together 1 - 10 s after the start bar sank, and the "[끊김]" line could not say what came before it):
    // a skill's moment on this screen - this PC's own piece's, or another's replayed on a puppet - goes into the second
    // before a stop (SectionPlaytest.Mark), each kind '첫' the first time in the round, as Sword Fight's do
    // (SwordFightFeelLog). The movement's frequent ones (a dive, a grab, a jump, a landing, a course hit, a key's feel)
    // are left out, and a kind is noted at most four times a second. SectionPlaytest is in the Pawn Rush assembly, which
    // does not see the pieces; this bridge sees both. Nothing is sent, nothing in the game reads it.
    static class PawnRushStopMoments
    {
        const float Gap = .25f;
        static readonly Dictionary<SkillFxKind, float> lastAt = new Dictionary<SkillFxKind, float>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Hook()
        {
            lastAt.Clear();
            RagdollPawn.SkillFx -= OnFx;
            RagdollPawn.SkillFx += OnFx;
        }

        static void OnFx(SkillFxEvent e)
        {
            if (PawnRushRound.Current == null) return;
            switch (e.kind)
            {
                case SkillFxKind.CourseDive: case SkillFxKind.CourseGrab: case SkillFxKind.CourseJump:
                case SkillFxKind.CourseLand: case SkillFxKind.CourseHit: case SkillFxKind.SkillFeel:
                    return;
            }
            float now = Time.unscaledTime;
            if (lastAt.TryGetValue(e.kind, out float at) && now - at < Gap) return;
            lastAt[e.kind] = now;
            SectionPlaytest.Mark("스킬 순간 " + e.kind);
        }
    }
}
