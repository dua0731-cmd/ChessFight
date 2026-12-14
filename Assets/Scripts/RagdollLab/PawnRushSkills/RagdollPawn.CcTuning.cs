using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// The hindrances' knobs on the piece (PawnRushCcTuning; 폰러쉬-스킬-재미_12-05/04_구현/cc.md): the clock held while it is
    /// down, the guard after one ends. With the knobs at their defaults nothing here changes a thing. Host only, as GiveCc.
    /// </summary>
    public partial class RagdollPawn
    {
        float ccGuardLeft, ccHeldFor;
        bool ccHeldDown;

        /// <summary>Host: <paramref name="kind"/> does not take now (the repeat guard after the last hindrance, or one still
        /// on). 콰당! always takes: a fall is not kept out (JY 11-26: falling over happens as it happens).</summary>
        bool CcGuarded(Cc4 kind)
        {
            if (kind == Cc4.Flop) return false;
            if (ccGuardLeft > 0f) return true;
            return PawnRushCcTuning.BlockWhileOn && ccLeft > 0f && cc != Cc4.Flop;
        }

        /// <summary>A hindrance (not 콰당!) has ended: the repeat guard starts (none at 0, as now).</summary>
        void StartCcGuard(Cc4 ended)
        {
            if (ended == Cc4.Flop || ended == Cc4.None) return;
            if (PawnRushCcTuning.RepeatGuard > 0f) ccGuardLeft = PawnRushCcTuning.RepeatGuard;
        }

        void TickCcGuard(float dt)
        {
            if (ccGuardLeft > 0f) ccGuardLeft -= dt;
        }

        /// <summary>A new hindrance (GiveCc) or none (ClearCc): its held clock starts from nothing.</summary>
        void ResetCcClock()
        {
            ccHeldFor = 0f;
            ccHeldDown = false;
        }

        /// <summary>Host, every step a hindrance is on (UpdateCc): true while its clock is held - the piece is down (knocked
        /// over or getting up; not its own dive), PauseWhileDown is on, and it has been held less than PauseCap. 콰당! is the
        /// fall itself, 납작이 goes by presses, 멈춤 holds the body: their clocks run as now. Up again, every PC is told the
        /// hindrance again with the time left (dir down: PawnRushSkillFx.CcLookFx starts its look over, quietly).</summary>
        bool CcClockHeld(float dt)
        {
            if (!PawnRushCcTuning.PauseWhileDown || cc == Cc4.Flop || cc == Cc4.Flat || cc == Cc4.Frozen) return false;
            // Down: limp from a fall (a dive is its own move, and BeginGetUp clears Diving, so a dive's getting up is not
            // counted either unless the fall was).
            bool down = (State == PawnState.Ragdoll && !Diving) || (State == PawnState.GettingUp && ccHeldDown);
            if (down)
            {
                if (ccHeldFor >= Mathf.Max(0f, PawnRushCcTuning.PauseCap)) return false;
                ccHeldFor += dt;
                ccHeldDown = true;
                return true;
            }
            if (ccHeldDown && State == PawnState.Active)
            {
                ccHeldDown = false;
                if (ccLeft > 0f && bodies != null && bodies.Length > (int)BodyId.Head && bodies[(int)BodyId.Head] != null)
                    Fx(SkillFxKind.S4Cc, this, bodies[(int)BodyId.Head].position + Vector3.up * 0.3f, Vector3.down, (int)cc, ccLeft);
            }
            return false;
        }
    }
}
