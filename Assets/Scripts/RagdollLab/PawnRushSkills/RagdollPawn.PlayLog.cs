using System;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// The match play log's one hook in the skills (2026-12-05, PawnRushPlayLog in RagdollLab.Net: what the skills and
    /// emotes are used for in a match, as [PRLOG] lines in Player.log). SkillHit tells it each hit it settled; nothing in
    /// the game listens, so the game plays the same with or without the log.
    /// </summary>
    public partial class RagdollPawn
    {
        /// <summary>A skill's hit settled on a piece (SkillHit; on the PC that simulates it): the hitter, the piece hit, the
        /// cause words and the result words. Only the play log listens; with nobody listening it costs nothing.</summary>
        public static event Action<RagdollPawn, RagdollPawn, string, string> SkillHitTaken;

        // (A listener's mistake must never cut a skill's hit short: it is caught here.)
        void PlayLogHit(RagdollPawn target, string cause, string result)
        {
            if (SkillHitTaken == null) return;
            try { SkillHitTaken(this, target, cause, result); }
            catch (Exception e) { UnityEngine.Debug.LogException(e); }
        }
    }
}
