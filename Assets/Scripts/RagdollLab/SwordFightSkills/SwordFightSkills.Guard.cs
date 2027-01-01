using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    // 2026-12-31 (R1229; the user: "왕의 반격은 칼 만 막고 스킬로 예를 들어 바닥으로 오는 스킬 내 몸으로 오는 스킬 같은 경우는 반격은 하지 말고 방패로
    // 막게끔 해야 해", "반격은 칼만 되고 ... 예외는 비숍 땅에서 오는 건 못막는 거지"): the king's raised guard (his F) against skills. A sword's cut is
    // blocked and answered as ever (Block). A skill's blow stops on his shield: nothing happens to him, nothing comes back at
    // whoever struck, and the guard goes on for what is left of it. Two get past it: the bishop coming up through the floor
    // under him (그림자 비숍), and an ultimate. A floor that falls away (성벽 붕괴) is no blow: he falls with it. Once he has begun
    // his counter the shield is gone: then it is the ladder's (HoldTier). The host decides, where every skill's blow lands
    // (Land) and where the queen's chain catches; a client hears of it as his block's moment (SfFxKind.KingParry, its order
    // SfBlock.Skill), so nothing new goes on the wire. Without third skills (Classic) the guard takes the sword only (R1049, D7).
    public partial class SwordFightSkills
    {
        /// <summary>How long he stays turned to the skill his shield has stopped, and how long it jolts him (s).</summary>
        const float ShieldTurn = 0.25f, ShieldJolt = 0.24f;
        /// <summary>How long after it no bump floors him or the one who struck: past the end of any skill that carries a body
        /// into his place (the knight come down on him, the bishop sliding through him), when the two are solid to one another
        /// again and come apart.</summary>
        const float ShieldBumps = 0.9f;

        /// <summary>When in his guard (its clock, s) his shield last stopped a skill; below 0, it has stopped none.</summary>
        float shieldAt = -1f;

        /// <summary>His guard is turned to where the skill it has just stopped came from.</summary>
        bool ShieldTurned => shieldAt >= 0f && StageTime - shieldAt < ShieldTurn;

        /// <summary>A third skill's blow.</summary>
        static bool ThirdBlow(SfFxKind kind) => kind == SfFxKind.KingDecreeDown || kind == SfFxKind.KingDecreeHit || kind == SfFxKind.RookKeepHit
            || kind == SfFxKind.KnightMoonHit || kind == SfFxKind.BishopShadeHit || kind == SfFxKind.QueenChainHit;

        /// <summary>Host: this is a king in his guard, and <paramref name="by"/>'s blow stops on his shield.</summary>
        bool ShieldTakes(SwordFightSkills by, SfFxKind kind) =>
            Guarding && !NetPuppet && by != null && SwordFightPawn.PriorityOn && SwordReworkNow.Has(SwordFeature.Third)
            && SwordThird.GuardShields(by.Piece, ThirdBlow(kind), HurtOf(kind) == SwordHurtKind.Ult);

        /// <summary>Host, each step of his guard: a body that comes at him with a skill floors him no more than its blow does.</summary>
        void ShieldStands()
        {
            if (SwordReworkNow.Has(SwordFeature.Third)) Pawn.SpareBumps(0.05f);
        }

        /// <summary>Host: it stops there. <paramref name="dir"/>: the way it would have thrown him.</summary>
        void ShieldStops(SwordFightSkills by, SfFxKind kind, string cause, Vector3 dir)
        {
            shieldAt = StageTime;
            // He turns to where it comes from: against its way (왕명's splits bring a piece down toward the king who struck).
            Vector3 from = kind == SfFxKind.KingDecreeDown ? Flat(dir) : -Flat(dir);
            if (from.sqrMagnitude > 1e-4f) Dir = from.normalized;
            Pawn.Face(Dir);
            Pawn.SpareBumps(ShieldBumps);
            by.Pawn.SpareBumps(ShieldBumps);
            Raise(SfFxKind.KingParry, by.Pawn, Pawn.bodies[(int)BodyId.Chest].position + Dir * 0.55f, Dir, 0f, (int)SfBlock.Skill);
            Say($"{Pawn.DisplayName}: 왕의 반격 — {by.Pawn.DisplayName}의 {cause}을(를) 방패로 막음 (반격 없음)");
        }
    }
}
