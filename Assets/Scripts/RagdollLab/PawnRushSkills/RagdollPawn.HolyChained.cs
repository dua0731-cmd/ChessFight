using ChessFight.Network;

namespace ChessFight.RagdollLab
{
    public partial class RagdollPawn
    {
        /// <summary>Something else moves this pawn now: a skill's flight, the bishop's chains, a rook's or a king's carry
        /// (Sword Fight, 2026-12-31: no skill of its own gets it out of one).</summary>
        public bool CarriedAlong => flight || HolyChained || chainCarry || castleCarry || kingCarry;

        /// <summary>R1049 (Sword Fight's priority rules, D10 "붙잡힌 기물의 주인은 하나다"; SwordFightSkills.Priority.cs): a
        /// bishop's ultimate (성검 소환, RagdollPawn.HolyDescent.cs) has this pawn in its chains - bound, reeled in, held
        /// under the sword - until the sword's blow throws it. Thrown, it is no longer held: it flies as any thrown piece
        /// does (a king may catch the edge on his way out). Read where the pawns are simulated (the host); it looks through
        /// the casters' own lists (a few pawns, a few held), so nothing is kept in step beside them.</summary>
        public bool HolyChained
        {
            get
            {
                for (int i = 0; i < All.Count; i++)
                {
                    var caster = All[i];
                    if (caster == null || caster == this || caster.hdHeld.Count == 0) continue;
                    for (int k = 0; k < caster.hdHeld.Count; k++)
                    {
                        var h = caster.hdHeld[k];
                        if (h.p == this && !h.thrown) return true;
                    }
                }
                return false;
            }
        }

        RagdollPawn chainsSeenBy;
        float chainsSeenAt;

        /// <summary>A PC that only draws the match: the moment the bishop's chains take someone (HdBindAll's DriveWarn), which names
        /// them. Who is held is not in the state it is sent.</summary>
        internal static void NoteChains(SkillFxKind kind, RagdollPawn by, RagdollPawn target)
        {
            if (kind != SkillFxKind.DriveWarn || by == null || target == null || !target.NetworkPuppet || by.PlanSkill != PawnRushSkillIds.HolyDescent) return;
            target.chainsSeenBy = by;
            target.chainsSeenAt = UnityEngine.Time.time;
        }

        /// <summary><see cref="HolyChained"/> on a PC that only draws the match (2027-01-01): from that moment until the sword's blow.</summary>
        internal bool ChainsSeen
        {
            get
            {
                var by = chainsSeenBy;
                if (!NetworkPuppet || by == null || UnityEngine.Time.time - chainsSeenAt > 12f) return false;
                if (by.PlanSkill != PawnRushSkillIds.HolyDescent || by.PlanPhaseNow != PlanPhase.Active) return false;
                int stage = by.PlanNote & HdStageMask;
                return stage >= HdBind && stage <= HdSword;
            }
        }
    }
}
