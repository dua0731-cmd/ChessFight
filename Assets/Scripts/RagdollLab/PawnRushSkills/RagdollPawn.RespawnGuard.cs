using System.Collections.Generic;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// R1034 (Docs/Skills/PAWN_RUSH_SKILL_PRIORITY_v0.1.md §4-1, D6; the user 12-08): a Pawn Rush respawn - back on a
    /// checkpoint after a fall, a kill zone or the water (SteamPawnRushLink.CheckRespawn, PlaytestSpawner.Respawned,
    /// LabGame.Respawn), or the R long press's way back (SteamPawnRushLink.PutBack) - clears every hindrance on the
    /// piece and keeps every skill off it for respawnGuard seconds (2): no state takes, nothing pushes, pulls or lifts it.
    /// Obstacles and bodies still meet it. Not a round's start or a section's move.
    ///
    /// Every PC is told (SkillFxKind.RespawnGuard) and counts the seconds itself: its enemies' screens blink its body
    /// meanwhile (PawnRushSkillFx.RespawnBlink.cs); its own screen, its teammates' and a spectator's draw it as always.
    /// </summary>
    public partial class RagdollPawn
    {
        /// <summary>Where a respawn's guard is given (the PC that simulates this piece): every hindrance gone at once,
        /// then the guard and its moment for every screen. Nothing without Pawn Rush skills (every other mode).</summary>
        public void RespawnGuard()
        {
            var s = PawnRushSkills;
            if (s == null || NetworkPuppet || bodies == null || bodies.Length == 0 || bodies[0] == null) return;
            ClearCc();          // the hindrance and its look now, not a step later (UpdateCc would end it under the guard)
            bindLeft = 0f;      // an old rope's tie (R138)
            float seconds = s.respawnGuard;
            if (seconds <= 0f) return;
            GuardFromSkills(seconds);
            Fx(SkillFxKind.RespawnGuard, this, bodies[0].position, FlatDir(facing, Vector3.forward), 0, seconds);
        }

        /// <summary>The renderers that draw this piece's body: its skin, and the small marker on its head when it has no
        /// model of its own. Not its nameplate (an OnGUI label) nor anything a skill hangs on it.</summary>
        public void BodyRenderers(List<Renderer> into)
        {
            if (skin != null) into.Add(skin);
            if (pieceMarker != null)
                foreach (var r in pieceMarker.GetComponentsInChildren<Renderer>(true))
                    if (r != null) into.Add(r);
        }
    }
}
