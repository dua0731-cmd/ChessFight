using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// R1120: a slippery floor (IFloorSlipReceiver) - the same slow speeding up, stopping and turning as the skills'
    /// 미끌미끌 (CcAccelScale), but not a status: no sound, no message, and it does not keep other hindrances
    /// off. The floor gives it again every moment the pawn stands on it; it runs out a moment after the pawn steps off.
    /// 12-26 (the user: "그에따른 폰 발바닥 허둥거림 표현해줘"): the feet scrabble while they do not get what they ask for.
    /// </summary>
    public partial class RagdollPawn
    {
        float floorSlipUntil = -1f;   // the fixed time the floor's slip runs out
        float floorSlipGrip = 1f;     // how much of 미끌미끌's grip that floor leaves

        public bool FloorSlip(float seconds, float grip = 1f)
        {
            if (seconds <= 0f) return false;
            floorSlipUntil = Mathf.Max(floorSlipUntil, Time.fixedTime + seconds);
            floorSlipGrip = Mathf.Clamp(grip, 0.05f, 1f);
            return true;
        }

        /// <summary>Whether a slippery floor is under the pawn's feet now (for readouts and checks).</summary>
        public bool OnSlipperyFloor => Time.fixedTime < floorSlipUntil;

        /// <summary>How much speeding up, stopping and turning take on a slippery floor: 미끌미끌's, times the floor's grip.</summary>
        float FloorSlipAccelScale => OnSlipperyFloor
            ? PawnRushCcTuning.Felt(Cc4.Slippery, CcParams != null ? Mathf.Clamp(CcParams.ccSlipAccel, 0.02f, 1f) : 0.2f) * floorSlipGrip
            : 1f;

        // ---------------------------------------------------------------- the feet on it

        const float ScrabbleFrom = 0.08f, ScrabbleFull = 0.45f;   // the speed not got yet, as a share of the top speed
        const float ScrabbleRunning = 0.4f;                       // at full speed the feet are still not sure of the ice
        const float ScrabbleIn = 10f, ScrabbleOut = 2.5f;         // 1/s
        const float ScrabbleSlow = 3.8f, ScrabbleFast = 5.4f;     // steps of one foot a second
        const float ScrabbleSwing = 52f, ScrabbleSlap = 24f;      // degrees: the legs, the soles
        const float ScrabbleSplay = 32f, ScrabbleBrace = 16f;     // degrees: a foot slipping out to its side, both legs ahead of or behind the body

        /// <summary>Off only in the check that compares the pond's ice with and without it.</summary>
        public static bool FloorSlipFeetOn = true;

        float slipFeet, slipStep, slipSway;

        /// <summary>How much the feet scrabble now (0 none, 1 all they can; for readouts and checks).</summary>
        public float SlipFeet => slipFeet;

        /// <summary>
        /// On a slippery floor the legs run on faster than the body gets going: quick uneven little steps, each foot
        /// slipping out to its side and its sole slapping, the legs left behind the body as it starts and thrown out ahead of
        /// it as it slides on. As much of it as the speed under the feet is short of (or past) what the player asks for, so it
        /// is strongest starting, turning about, letting go and carried down a glaze. Legs and feet only, blended over
        /// the stride: the gait's own clock (step sounds, push-off) is left alone. It is the simulated body's pose, so
        /// the other PCs see it in the snapshot like any step.
        /// </summary>
        void FloorSlipFeet(bool air, float dt, ref Quaternion thighL, ref Quaternion thighR, ref Quaternion footL, ref Quaternion footR)
        {
            bool on = FloorSlipFeetOn && OnSlipperyFloor && !air && State == PawnState.Active && !Climbing && !Floating && struggleTimer <= 0f;
            float want = 0f, brace = 0f;
            if (on)
            {
                Vector3 go = Vector3.ClampMagnitude(Flat(input.move), 1f);
                Vector3 over = Flat(anchorVel - carryVel) / Mathf.Max(0.1f, TopSpeed);   // with a glaze's drift, past the floor
                Vector3 past = over - go;
                want = Mathf.InverseLerp(ScrabbleFrom, ScrabbleFull, past.magnitude);
                if (go.sqrMagnitude > 0.0025f) want = Mathf.Max(want, ScrabbleRunning);
                brace = ScrabbleBrace * Mathf.Clamp(Vector3.Dot(past, facing), -1f, 1f);
            }
            slipFeet = Mathf.MoveTowards(slipFeet, want, (want > slipFeet ? ScrabbleIn : ScrabbleOut) * dt);
            if (slipFeet <= 0f)
            {
                slipStep = gait;   // it takes over from the leg that is in front
                return;
            }
            const float Turn = Mathf.PI * 2f;
            slipStep = Mathf.Repeat(slipStep + Mathf.Lerp(ScrabbleSlow, ScrabbleFast, slipFeet) * Turn * dt, Turn);
            slipSway = Mathf.Repeat(slipSway + 1.3f * Turn * dt, Turn);
            if (!on) return;
            float sway = Mathf.Sin(slipSway);
            float phaseR = slipStep + Mathf.PI + 0.6f * sway;   // never quite opposite: no even run
            float l = Mathf.Sin(slipStep), r = Mathf.Sin(phaseR);
            float swingL = ScrabbleSwing * (1f + 0.2f * sway), swingR = ScrabbleSwing * (1f - 0.2f * sway);
            // A foot slips out as it pushes back (negative Z is outward on the left, positive on the right).
            float outL = ScrabbleSplay * Mathf.Clamp01(-Mathf.Cos(slipStep)), outR = ScrabbleSplay * Mathf.Clamp01(-Mathf.Cos(phaseR));
            // Forward is positive here; no further than the hip goes (HipSwingLimit).
            float x = Mathf.Clamp(swingL * l + brace, -HipSwingLimit, HipSwingLimit), y = Mathf.Clamp(swingR * r + brace, -HipSwingLimit, HipSwingLimit);
            float share = slipFeet;
            thighL = Quaternion.Slerp(thighL, Quaternion.Euler(-x, 0f, -outL), share);
            thighR = Quaternion.Slerp(thighR, Quaternion.Euler(-y, 0f, outR), share);
            footL = Quaternion.Slerp(footL, Quaternion.Euler(Mathf.Clamp(0.75f * x - ScrabbleSlap * Mathf.Cos(slipStep), -38f, 38f), 0f, 0.5f * outL), share);
            footR = Quaternion.Slerp(footR, Quaternion.Euler(Mathf.Clamp(0.75f * y - ScrabbleSlap * Mathf.Cos(phaseR), -38f, 38f), 0f, -0.5f * outR), share);
        }
    }
}
