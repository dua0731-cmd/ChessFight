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

        /// <summary>2026-12-31 (개편판; the user: "킹은 왕의 귀환이 우클릭. 왕의 반격 f 왕명 e키"): with third skills, the piece whose
        /// edge skill is the right click and whose third is E: the king. Every other piece has its edge skill on E and its
        /// third on the right click.</summary>
        public static bool EdgeOnClick(PieceKind kind) => kind == PieceKind.King;

        /// <summary>2026-12-31 (개편판; the user: "비숍 대각선 미끄럼틀을 가장자리 말고 판 전체에서도 가능 하게 해", and the queen's 암전
        /// before it): the pieces whose E skill goes from anywhere on the board.</summary>
        public static bool EdgeAnywhere(PieceKind kind) => kind == PieceKind.Queen || kind == PieceKind.Bishop;

        /// <summary>2026-12-31 (개편판; the user: "왕의 반격 대각선 미끄럼틀 같은 경우는 상대에게 맞아도 스킬을 쓸 수 있게 해줘"): the pieces with a
        /// skill that goes though they have just been hit: the king's F (his guard) and the bishop's E (his slide). Knocked
        /// down they stand up into it.</summary>
        public static bool GoesStruck(PieceKind kind) => kind == PieceKind.King || kind == PieceKind.Bishop;

        /// <summary>2026-12-31 (개편판; the user: "왕의 반격은 칼 만 막고 스킬로 예를 들어 바닥으로 오는 스킬 내 몸으로 오는 스킬 같은 경우는 반격은 하지 말고 방패로
        /// 막게끔 해야 해", "예외는 비숍 땅에서 오는 건 못막는 거지"): the king's raised guard stops this skill's blow on his shield, and does not
        /// answer it (only a sword's cut is answered). Every skill's blow but the bishop's who comes up through the floor
        /// under him (그림자 비숍), and never an ultimate's.</summary>
        /// <param name="by">The piece whose skill strikes.</param>
        /// <param name="third">It is that piece's third skill.</param>
        /// <param name="ultimate">It is an ultimate's blow.</param>
        public static bool GuardShields(PieceKind by, bool third, bool ultimate) => !ultimate && !(third && by == PieceKind.Bishop);

        /// <summary>The third skill's cooldown (s): longer than the piece's F (6 to 9), no longer than its E (12 to 20).</summary>
        public static float Cooldown(PieceKind kind)
        {
            switch (kind)
            {
                case PieceKind.King: return 14f;
                case PieceKind.Queen: return 10f;   // 2027-01-01 balance: was 12
                case PieceKind.Rook: return 14f;
                case PieceKind.Bishop: return 18f;   // 2027-01-01 balance: was 14
                case PieceKind.Knight: return 12f;
                default: return 0f;
            }
        }

        /// <summary>A blow that lands on several: the first takes all of it, the second 70%, every one after half - the
        /// queen's thrust's 3.72 / 2.6 / 1.86 m.</summary>
        public static float Share(int order) => order <= 0 ? 1f : order == 1 ? 0.7f : 0.5f;

        /// <summary>How far the <paramref name="order"/>th piece of a blow is thrown (m), never past <see cref="MaxPush"/>.</summary>
        public static float Push(float metres, int order) => Math.Min(MaxPush, Math.Max(0f, metres)) * Share(order);

        // ---- 왕관 검진 (the reworked queen's F). 2026-12-31, the user: "f를 누르면 천천히 돌아가는 칼과 상대가 다가오면 그 특정 칼이 상대를 때리는".

        /// <summary>The share of the hold the swords take to come up to their slow turn, and to come to rest on their rays.</summary>
        const float CrownRise = 0.12f, CrownSettle = 0.2f;

        /// <summary>How far round the eight swords have gone (degrees) <paramref name="u"/> (0..1) of the way through the
        /// hold: slow and even, eased in and out, all of <paramref name="whole"/> at the end. A whole number of eighths, so
        /// they come to rest on the rays she began with.</summary>
        public static float CrownTurn(float u, float whole)
        {
            u = Math.Min(1f, Math.Max(0f, u));
            float v = 1f / (1f - (CrownRise + CrownSettle) * 0.5f), s;
            if (u < CrownRise) s = v * u * u / (2f * CrownRise);
            else if (u < 1f - CrownSettle) s = v * (u - CrownRise * 0.5f);
            else s = 1f - v * (1f - u) * (1f - u) / (2f * CrownSettle);
            return whole * s;
        }

        /// <summary>The sword nearest a bearing: of the swords left (<paramref name="mask"/>, a bit each, sword i at
        /// <paramref name="turn"/> + 45 i degrees), the one the fewest degrees from <paramref name="bearing"/> (the lower
        /// number where two are as near). -1 with none left.</summary>
        public static int CrownNearest(int mask, float turn, float bearing)
        {
            int best = -1;
            float least = float.MaxValue;
            for (int i = 0; i < 8; i++)
            {
                if ((mask & (1 << i)) == 0) continue;
                float off = Math.Abs((bearing - turn - 45f * i) % 360f);
                if (off > 180f) off = 360f - off;
                if (off >= least - 1e-3f) continue;
                least = off;
                best = i;
            }
            return best;
        }

        // ---- 암전 (the reworked queen's E). 2026-12-31, the user: "암전을 가장자리 말고 플레이어 위치에 따라서 판 전체에 할 수 있으며 상대 플레이어는 암전으로 가둬지고".

        /// <summary>Someone the dark has is let go only this much past its edge (m), so that nobody at the wall flickers in and out of it.</summary>
        public const float DarkSlack = 0.35f;

        /// <summary>The dark has a piece this far from its middle (m): it takes who is within its edge, and keeps who it
        /// has a little past it.</summary>
        public static bool DarkTakes(float metres, float zone, bool caught) => metres <= zone + (caught ? DarkSlack : 0f);

        /// <summary>The fastest a piece walking in the dark may go toward its wall (m/s) with <paramref name="room"/> metres
        /// left to it: less the nearer it is, none at it, and gently back in past it.</summary>
        public static float DarkWall(float room) => Math.Max(-1.5f, room / 0.1f);
    }
}
