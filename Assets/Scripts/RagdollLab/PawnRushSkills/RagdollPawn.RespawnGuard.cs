using System.Collections.Generic;
using ChessFight.Network;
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

        /// <summary>
        /// R1234 (the user, 12-30: "룩 힘세지기 후 리스폰 하면 쿨 초기화 되는 버그 혹시 다른 스킬도 죽으면 스킬이 초기화 되는지도
        /// 확인해"): most skills' cooldowns run from their end, and a respawn only dropped the one under way - it could go again at
        /// once (a strongman's 15 s, the walls, the sermon, the pin, the stomp ... all of them; cooldowns already running were
        /// kept). Before a Teleport drops it (a fall, a kill zone, the water, the way back): the skill has been used, as
        /// one cut by a knockdown has (RunSlots), and its whole cooldown runs from here. Not one still aimed; one whose cooldown
        /// began at its key keeps what is left of it; the bishop's rope starts its own as it drops (ClearLasso); an ultimate
        /// has its gauge (and Sword Fight, which drives those on this body, its own rules).
        /// </summary>
        void SpendCutSkill()
        {
            var s = PawnRushSkills;
            if (s == null || NetworkPuppet || !SkillRunning || activeSlot < 0 || activeSlot >= slotCd.Length) return;
            if (PawnRushSkillIds.Ultimate(PawnRushSkillIds.BaseOf(activeSkill)) || UltSlotOnGauge(activeSlot)) return;
            cdSlot = activeSlot;
            if (SlotChargesMax(cdSlot) > 1 ? chargeSpent[cdSlot] : slotCd[cdSlot] > 0f) return;   // (begun at its key already)
            float seconds;
            if (planPhase != PlanPhase.None)
            {
                if (!PlanSpent) return;
                seconds = NewSkillCooldown(activeSkill, s);
            }
            else if (chainPhase != ChainPhase.None) seconds = ChainCooldown(s);
            else if (skillStage != SkillStage.None && !Aiming && lassoPhase == LassoPhase.None && cordPhase == CordPhase.None) seconds = PieceCooldown(s);
            else return;
            Log($"{DisplayName}: {PawnRushSkillBook.Name(activeSkill)} 끊김 (되살아남)");
            StartCooldown(seconds);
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
