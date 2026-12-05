using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// The pawn's 첫 두걸음 (171) by its knobs (PawnStepFeel; 12-05, JY: "그마저도 폰은 이전 버전에 비해 답답해졌어"). With
    /// every knob at its default nothing here changes what UpdateStepsDiag (RagdollPawn.SetFourJY.cs) does: the end goes
    /// straight to JyEndSteps, the jump in the steps is taken away as before. Host side (UpdateSetFourStates and the keys
    /// run on the PC that drives the piece); nothing new on the wire.
    ///
    ///   the start    the sprint the pawn had is noted (KeepSprint gives it back at the end)
    ///   the steps    a jump cuts them short and goes (JumpCuts), across no faster than the sprint (JumpCutSpeed) - only
    ///                with a foot on the floor (AirGrace), so never from past an edge
    ///   the end      on the floor, not on a wall, not after pushing an enemy: Carry of the speed stays on (JyEndSteps
    ///                first - the stop, the end, the cooldown as ever - then the share kept is given back)
    ///   after        while that speed is over the sprint: a jump or a dive press brings it down to JumpCutSpeed before
    ///                they go; off the floor it comes down at once; CarryShed takes the part over the run's top off faster
    /// </summary>
    public partial class RagdollPawn
    {
        // The sprint blend at the press, how long the steps have been off the floor, the time left in which the speed they
        // left is watched (0 = none) and how long the pawn has been off the floor in it.
        float stepFeelSprint, stepFeelAir, stepFeelAfter, stepFeelAfterAir;

        /// <summary>The longest the speed the steps left is watched (s); it is let go sooner, once no faster than a sprint
        /// (8.6 m/s comes down to the sprint in 1.25 s at the body's own 4 m/s², 15 m/s in 2.9 s).</summary>
        const float StepFeelAfterMax = 4f;

        /// <summary>The body is the pawn's own to trim: on its feet or in the air by itself - not thrown by a launch pad
        /// (its arc is the pad's), held, on a rope or a wall, in the water, or in another skill.</summary>
        bool StepFeelFree =>
            State == PawnState.Active && !Floating && !Climbing && rope == null && !BeingHeld && !launched && !dashing
            && planPhase == PlanPhase.None;

        /// <summary>The key went (UpdateStepsDiag, PlanPhase.None).</summary>
        void StepFeelBegin()
        {
            stepFeelSprint = sprintBlend;
            stepFeelAir = 0f;
            stepFeelAfter = 0f;
        }

        /// <summary>Before the run, the crouch or the steps under way (SetFourJYKeys): no jump (origin/main), or - JumpCuts,
        /// in the steps, a foot still on the floor - the jump ends them and goes this step.</summary>
        void StepFeelKeys()
        {
            if (planPhase != PlanPhase.Windup && planPhase != PlanPhase.Active) return;
            stepFeelAir = Grounded ? 0f : stepFeelAir + Time.fixedDeltaTime;
            if (!input.jump) return;
            var s = PawnRushSkills;
            if (PawnStepFeel.JumpCuts && s != null && planPhase == PlanPhase.Active && dashing && planNote != JyLungeNote
                && stepFeelAir <= PawnStepFeel.AirGrace)
            {
                // (Before the run, not in RunSlots: the cooldown goes on the steps' own slot, as RunSlots points it.)
                int was = cdSlot;
                if (activeSlot >= 0) cdSlot = Mathf.Clamp(activeSlot, 0, slotCd.Length - 1);
                StepFeelEnd(s, true);   // (no dash now: PreSkills does not root the keys, the jump goes)
                cdSlot = was;
                return;
            }
            input.jump = false;
        }

        /// <summary>The steps are over (their time, a wall, an enemy met: UpdateStepsDiag) or cut by a jump (StepFeelKeys).</summary>
        void StepFeelEnd(PawnRushSkillParams s, bool jumped)
        {
            if (!jumped && PawnStepFeel.Carry <= 0f && !PawnStepFeel.KeepSprint)
            {
                JyEndSteps(s);   // (origin/main: it stands where they took it)
                return;
            }
            Vector3 own = Flat(bodies[0].linearVelocity) - carryVel;
            Vector3 keep = Vector3.zero;
            if (jumped) keep = StepFeelTrimmed(own, StepFeelCap());
            else if (PawnStepFeel.Carry > 0f && Grounded && !jyStepHit && !WallAhead(dashBase * Time.fixedDeltaTime + 0.25f, out _))
                keep = own * Mathf.Clamp01(PawnStepFeel.Carry);
            JyEndSteps(s);   // the stop, the end, the cooldown - as ever; then what is kept goes back on
            if (PawnStepFeel.KeepSprint) sprintBlend = Mathf.Max(sprintBlend, stepFeelSprint);
            if (keep.sqrMagnitude < 0.0025f) return;
            AddVelocity(keep);
            anchorVel = keep + carryVel;
            stepFeelAfter = jumped ? 0f : StepFeelAfterMax;
            stepFeelAfterAir = 0f;
        }

        /// <summary>Before the run, every step (SetFourKeys): the speed the steps left still on, a jump or a dive takes off
        /// no faster across than JumpCutSpeed (a step's speed never carries into the air).</summary>
        void StepFeelAfterKeys()
        {
            if (stepFeelAfter <= 0f) return;
            if (!StepFeelFree)
            {
                stepFeelAfter = 0f;   // something else has the body now (another skill, a pad, a hand, the water)
                return;
            }
            if (!input.jump && !input.shove) return;
            StepFeelTrim(StepFeelCap());
            stepFeelAfter = 0f;
        }

        /// <summary>Every step (UpdateSetFourJYStates, the host's): the speed the steps left - off the floor it comes down to
        /// JumpCutSpeed at once, CarryShed takes the part over the run's top off faster, and once it is no faster than a
        /// sprint there is nothing left to watch.</summary>
        void StepFeelTick(float dt)
        {
            if (stepFeelAfter <= 0f) return;
            stepFeelAfter -= dt;
            if (!StepFeelFree)
            {
                stepFeelAfter = 0f;
                return;
            }
            float cap = StepFeelCap();
            stepFeelAfterAir = Grounded ? 0f : stepFeelAfterAir + dt;
            if (stepFeelAfterAir > PawnStepFeel.AirGrace)
            {
                StepFeelTrim(cap);   // run off an edge on it: no farther than a sprint run off it
                stepFeelAfter = 0f;
                return;
            }
            float speed = (anchorVel - carryVel).magnitude, top = TopSpeed;
            if (PawnStepFeel.CarryShed > 0f && speed > top)
            {
                speed = Mathf.Max(top, speed - PawnStepFeel.CarryShed * dt);
                StepFeelTrim(speed);
            }
            if (speed <= cap + 0.05f) stepFeelAfter = 0f;
        }

        /// <summary>The most speed across a jump off the steps takes: JumpCutSpeed, or the sprint's top (more on a speed lane).</summary>
        float StepFeelCap() =>
            PawnStepFeel.JumpCutSpeed > 0f ? PawnStepFeel.JumpCutSpeed : Mathf.Max(TopSpeed, SprintTop(P) * pieceStats.Move);

        /// <summary>The body's and the anchor's speed over the ground no more than <paramref name="cap"/> (a moving floor's
        /// own speed kept, as HaltDash keeps it).</summary>
        void StepFeelTrim(float cap)
        {
            Vector3 own = Flat(bodies[0].linearVelocity) - carryVel;
            Vector3 cut = StepFeelTrimmed(own, cap);
            if ((cut - own).sqrMagnitude > 1e-6f) AddVelocity(cut - own);
            anchorVel = StepFeelTrimmed(anchorVel - carryVel, cap) + carryVel;
        }

        static Vector3 StepFeelTrimmed(Vector3 v, float cap)
        {
            float m = v.magnitude;
            return m > cap && m > 1e-4f ? v * (Mathf.Max(0f, cap) / m) : v;
        }
    }
}
