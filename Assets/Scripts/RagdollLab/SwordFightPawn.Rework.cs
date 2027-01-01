using System.Collections.Generic;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>JY-sword-rework: what kind of hit a knockdown was, for the hurt meter's gain (SwordTune.Hurt*).</summary>
    public enum SwordHurtKind : byte { Sword, Skill, Edge, Ult, Board }

    /// <summary>R1049 (the skill priority rules, Docs/Skills/SWORD_FIGHT_SKILL_PRIORITY_v0.1.md): what a blow through the
    /// door did. Landed: floored and thrown, as before. Held: its target is in the active part of a skill of a higher
    /// tier (E over F over the sword) - not floored, not thrown, hurt all the same. Bounced: its target drives its
    /// ultimate - nothing at all.</summary>
    public enum SwordLanding : byte { Landed, Held, Bounced }

    // JY-sword-rework (2026-12-05, Core/SwordVariants.cs): the new versions' side of the sword fighter - the hurt meter and the
    // one door every Sword Fight knockdown goes through, with the cut after a skill (연계 베기). It all runs where the fight is
    // simulated (the host, offline); a client sees the meter in the match text. Classic reaches nothing here but the door's
    // first line: main's TakeHit.
    public sealed partial class SwordFightPawn
    {
        /// <summary>The hurt meter, 0..100 (the Hurt switch; the host's number, a client shows the match text's).</summary>
        public float Hurt { get; private set; }

        // ---------------------------------------------------------------- the hurt meter and the door

        // Seconds since this piece was last hit (HurtFade), and what follow-up hits have added to the knockdown it is in
        // (DownDelay's cap is per knockdown).
        float sinceHurt, downGranted;
        // 연계 베기 (Combo, 2026-12-29): seconds since a skill last landed on this piece, -1 with none waiting for its cut.
        float sinceSkill = -1f;
        /// <summary>연계 베기: a skill has just landed on this piece and the next cut on it throws further (the host's).</summary>
        public bool ComboOpen => sinceSkill >= 0f && SwordRework.Combo(SwordReworkNow.Settings, sinceSkill) > 1f;

        /// <summary>
        /// Every Sword Fight knockdown goes through here (the click cut, the skills, the ultimates, the floor, the board's
        /// moves): <paramref name="push"/> as RagdollPawn.TakeHit takes it (SameFall already applied). In Classic it is
        /// exactly <c>target.TakeHit(push, seconds, stamina, drop)</c>. In the new versions it reads and fills the target's
        /// hurt meter (Sway, SlowRise, DownDelay) and the ultimate gauges of both pieces (UltGauge).
        /// <paramref name="by"/> may be null (the board, the floor). R1049: it answers what the blow did (the priority
        /// rules: <see cref="SwordLanding"/>).
        /// </summary>
        public static SwordLanding Down(RagdollPawn target, Vector3 push, float seconds, float stamina, bool drop, SwordHurtKind kind, SwordFightSkills by)
        {
            if (target == null) return SwordLanding.Bounced;
            // Classic, outside a match, a machine that only sees the fight: main's call and nothing else.
            if (!SwordReworkNow.On || target.NetworkPuppet) { target.TakeHit(push, seconds, stamina, drop); return SwordLanding.Landed; }
            var fighter = target.GetComponent<SwordFightPawn>();
            if (fighter == null || fighter.Pawn == null) { target.TakeHit(push, seconds, stamina, drop); return SwordLanding.Landed; }
            // 2026-12-06 (RushUlt): a piece driving its Pawn Rush ultimate is not knocked down (a fall still counts).
            if (fighter.Skills != null && fighter.Skills.RushDriving) return SwordLanding.Bounced;
            // R1049 (D5): the active part of its own skill holds against a blow of a lower tier - hurt, not floored.
            if (fighter.Skills != null && TierOf(kind) < fighter.Skills.HoldTier)
            {
                fighter.ReworkHeld(kind, by);
                return SwordLanding.Held;
            }
            fighter.ReworkHit(push, seconds, stamina, drop, kind, by);
            return SwordLanding.Landed;
        }

        /// <summary>R1049: the priority rules run (every new version; Classic strikes as it did).</summary>
        public static bool PriorityOn => SwordReworkNow.On;

        /// <summary>R1049: a blow's tier on the ladder - the sword 0, an F skill 1, an edge skill 2.
        /// An ultimate is above them, and the floor (a collapse, an erased square, the board's own pieces) is outside the
        /// ladder: nothing holds against either.</summary>
        static int TierOf(SwordHurtKind kind)
        {
            switch (kind)
            {
                case SwordHurtKind.Sword: return 0;
                case SwordHurtKind.Skill: return 1;
                case SwordHurtKind.Edge: return 2;
                default: return 3;
            }
        }

        /// <summary>R1049 (D5): a blow this piece's running skill held against. It is not floored and not thrown; its
        /// hurt meter and both ultimate gauges gain as for a blow that landed.</summary>
        void ReworkHeld(SwordHurtKind kind, SwordFightSkills by)
        {
            var s = SwordReworkNow.Settings;
            var tune = SwordReworkNow.Tune;
            if (s.Has(SwordFeature.Hurt))
            {
                Hurt = SwordRework.Hurt(Hurt, Gain(tune, kind));
                sinceHurt = 0f;
            }
            if (s.Has(SwordFeature.UltGauge))
            {
                if (by != null && by.Pawn != null && by.Pawn.Team != Pawn.Team) by.AddUlt(tune.UltPerHit);
                if (Skills != null) Skills.AddUlt(tune.UltPerHurt);
            }
        }

        /// <summary>R1049 (D5): the flash of a hit on a piece that held against it (every screen, as a cut's).</summary>
        internal void HeldFlash(SwordFightPawn by) => FlashHit(CutFlash, by);

        void ReworkHit(Vector3 push, float seconds, float stamina, bool drop, SwordHurtKind kind, SwordFightSkills by)
        {
            var s = SwordReworkNow.Settings;
            var tune = SwordReworkNow.Tune;
            bool hurtOn = s.Has(SwordFeature.Hurt);
            float before = Hurt;
            // Sway: the more hurt, the further (by the meter before this hit).
            if (hurtOn) push *= SwordRework.Fly(s, before);
            // 연계 베기: the cut after a skill's hit, once (the switch off, no skill before it, too late: times 1).
            float combo = kind == SwordHurtKind.Sword ? SwordRework.Combo(s, sinceSkill) : 1f;
            push *= combo;
            // 2026-12-29 (개편판, SwordVariant.Trio): the knockdown's two rules no longer wait for the hurt meter - a version
            // without the meter still keeps a downed piece's count (DownDelay). Every version before it has the meter
            // wherever it has either rule, so they play as they did.
            float left = Pawn.KnockdownLeft;
            // DownDelay: a piece already down keeps what it still owes and gains a little, up to the knockdown's cap -
            // instead of a fresh count every hit (so rolling a downed piece to the edge still works, but not for ever).
            if (left > 0f && s.Has(SwordFeature.DownDelay)) seconds = SwordRework.DownAgain(s, left, seconds, ref downGranted);
            else
            {
                // SlowRise: a fresh knockdown lasts longer the more hurt the piece is (the blow's own seconds without it).
                if (hurtOn) seconds = SwordRework.Down(s, before, seconds);
                downGranted = 0f;
            }
            Pawn.TakeHit(push, seconds, stamina, drop);
            if (seconds <= 0f && push.sqrMagnitude <= 1e-4f) return;   // nothing landed
            // (Every screen shows that cut: a moment like the skills', SwordFightSkills.Third.cs.)
            if (combo > 1f && by != null) by.RaiseCombo(Pawn, push);
            // 연계 베기: a skill's hit opens the window, a cut closes it (an ultimate, the board and the floor leave it).
            if (kind == SwordHurtKind.Skill || kind == SwordHurtKind.Edge) sinceSkill = s.Has(SwordFeature.Combo) ? 0f : -1f;
            else if (kind == SwordHurtKind.Sword) sinceSkill = -1f;
            if (hurtOn)
            {
                Hurt = SwordRework.Hurt(Hurt, Gain(tune, kind));
                sinceHurt = 0f;
            }
            if (s.Has(SwordFeature.UltGauge))
            {
                if (by != null && by.Pawn != null && by.Pawn.Team != Pawn.Team) by.AddUlt(tune.UltPerHit);
                if (Skills != null) Skills.AddUlt(tune.UltPerHurt);
            }
        }

        static float Gain(SwordTune t, SwordHurtKind kind)
        {
            switch (kind)
            {
                case SwordHurtKind.Skill: return t.HurtSkill;
                case SwordHurtKind.Edge: return t.HurtEdge;
                case SwordHurtKind.Ult: return t.HurtUlt;
                case SwordHurtKind.Board: return t.HurtBoard;
                default: return t.HurtSword;
            }
        }

        /// <summary>The new versions' step where the fight is run (FixedUpdate, alive): the meter fading while the piece is
        /// left alone (HurtFade).</summary>
        void StepRework(float dt)
        {
            var s = SwordReworkNow.Settings;
            var t = SwordReworkNow.Tune;
            sinceHurt += dt;
            if (sinceSkill >= 0f && (sinceSkill += dt) > t.ComboWindow) sinceSkill = -1f;
            if (Hurt > 0f && s.Has(SwordFeature.Hurt) && s.Has(SwordFeature.HurtFade) && sinceHurt >= t.FadeAfter)
                Hurt = Mathf.Max(0f, Hurt - t.FadeRate * dt);
        }

        /// <summary>A fall or a new round (Respawn, Eliminate): the meter empty.</summary>
        void ClearRework()
        {
            Hurt = 0f; sinceHurt = 0f; downGranted = 0f; sinceSkill = -1f;
        }

        /// <summary>This PC took over as host (SwordFightMatch.TakeOver): the meter as the old host last sent it (the match
        /// text's), its fade starting afresh. The meter lived only on the old host's PC (review #3).</summary>
        internal void AdoptHurt(float h)
        {
            Hurt = Mathf.Clamp(h, 0f, 100f);
            sinceHurt = 0f; downGranted = 0f;
        }

        // The charged cut (모아 베기: hold the button through a cut, let go for the piece's own strong cut) stood here from
        // 2026-12-05 to 2027-01-01, when the user scrapped it for good ("참고로 모아 베기는 완전 폐기야"): never bring it back. What it
        // was for is the cut after a skill now (연계 베기, above). Its numbers on the wire are retired, not given to another:
        // SfFxKind 49 to 52, SwordCause 7, SwordFeature's bit 9, two bits of a fighter in the match text.

        /// <summary>A click cut's hit, the new versions (DetectClickHit): the upper body's extra thrown as far as the door will
        /// throw the push (Sway reads the meter before this hit fills it).</summary>
        void ReworkCut(SwordFightPawn victim, ref Vector3 topple) => topple *= SwordRework.Fly(SwordReworkNow.Settings, victim.Hurt);
    }
}
