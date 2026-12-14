namespace ChessFight.RagdollLab
{
    public partial class RagdollPawn
    {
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
    }
}
