using System;

namespace ChessFight.Network
{
    /// <summary>What a right click is in Sword Fight (<see cref="SwordThird.Click"/>).</summary>
    public enum SwordRightClick : byte { Nothing, CancelAim, Ultimate, Third }

    /// <summary>
    /// 2026-12-29 (개편판, SwordFeature.Third; the user: "스킬은 모든 기물 폰은 안나옴 3개까지 늘릴 생각이야"): the rules of
    /// the third skill that need no Unity - which right click is its key, its cooldowns, and what each piece after the
    /// first takes of a blow that lands on several. Pure functions; the skill itself is SwordFightSkills.Third.cs.
    /// Every number here is a first number (Docs/GameModes/SwordFight/SKILL_REWORK_PLAN_v0.1.md, 5 and 6): to be measured.
    /// </summary>
    public static class SwordThird
    {
        /// <summary>After a right click that called an aim off, the third skill does not go for this long (the same
        /// click, or the hand still on the button, would spend it).</summary>
        public const float AimGuard = 0.3f;

        /// <summary>A third skill never throws further than this (m): the rook's wave and the queen's thrust, today's
        /// longest.</summary>
        public const float MaxPush = 3.72f;

        /// <summary>A third skill floors for this long (s), a cut's and a skill's knockdown.</summary>
        public const float Knockdown = 0.65f;

        /// <summary>
        /// What the right click does now. An aim is called off as it always was, and the click is spent on that. A
        /// running ultimate keeps the click (the queen's descent). Else, with the switch on and the guard after an aim
        /// call-off over, it is the third skill's key.
        /// </summary>
        /// <param name="third">The match has the third skill (SwordFeature.Third) and the piece has one.</param>
        /// <param name="aiming">The piece aims its F, or the bishop his diagonal.</param>
        /// <param name="ultimate">The piece's ultimate runs.</param>
        /// <param name="sinceAimOff">Seconds since a right click last called an aim off (large with none).</param>
        public static SwordRightClick Click(bool third, bool aiming, bool ultimate, float sinceAimOff)
        {
            if (aiming) return SwordRightClick.CancelAim;
            if (ultimate) return SwordRightClick.Ultimate;
            if (!third || sinceAimOff < AimGuard) return SwordRightClick.Nothing;
            return SwordRightClick.Third;
        }

        /// <summary>The third skill's cooldown (s): between the piece's F (5.5 to 8.5) and its E (12 to 20).</summary>
        public static float Cooldown(PieceKind kind)
        {
            switch (kind)
            {
                case PieceKind.King: return 14f;
                case PieceKind.Queen: return 12f;
                case PieceKind.Rook: return 14f;
                case PieceKind.Bishop: return 14f;
                case PieceKind.Knight: return 12f;
                default: return 0f;
            }
        }

        /// <summary>A blow that lands on several: the first takes all of it, the second 70%, every one after half - the
        /// queen's thrust's 3.72 / 2.6 / 1.86 m.</summary>
        public static float Share(int order) => order <= 0 ? 1f : order == 1 ? 0.7f : 0.5f;

        /// <summary>How far the <paramref name="order"/>th piece of a blow is thrown (m), never past <see cref="MaxPush"/>.</summary>
        public static float Push(float metres, int order) => Math.Min(MaxPush, Math.Max(0f, metres)) * Share(order);
    }
}
