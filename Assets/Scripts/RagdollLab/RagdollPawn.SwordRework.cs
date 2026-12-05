using UnityEngine;

namespace ChessFight.RagdollLab
{
    // JY-sword-rework (2026-12-05, Core/SwordVariants.cs): what Sword Fight's new versions read of a knockdown. Getters only -
    // no mode plays differently because of this file. The rule itself lives in the mode (SwordFightPawn.Down): a hit on a
    // piece that is already down passes what it still owes plus a little (DownDelay) instead of a fresh count, which
    // Knockdown already takes as "this much more lying" (it restarts the count at the seconds a hit carries).
    public partial class RagdollPawn
    {
        /// <summary>Seconds of lying the pawn still owes before it gets up (BeginGetUp); 0 when it is not knocked down
        /// (standing, getting up, in a dive). A hit's knockdown counts time spent lying (knockdownHold), a fall without one
        /// plain time (GetUpDelay). The host's number: a network puppet keeps no count and reads 0.</summary>
        public float KnockdownLeft => NetworkPuppet || State != PawnState.Ragdoll || Diving ? 0f
            : knockdownHold > 0f ? Mathf.Max(0f, knockdownHold - knockdownLying)
            : Mathf.Max(0f, GetUpDelay(P) - stateTimer);

        /// <summary>The lying a hit's knockdown asked for in all (0 when not down, or down without a hit's count).</summary>
        public float KnockdownHold => NetworkPuppet || State != PawnState.Ragdoll || Diving ? 0f : knockdownHold;
    }
}
