using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// R1120: a slippery floor (IFloorSlipReceiver) - the same slow speeding up, stopping and turning as the skills'
    /// 미끌미끌 (CcAccelScale), but not a status: no look, no sound, no message, and it does not keep other hindrances
    /// off. The floor gives it again every moment the pawn stands on it; it runs out a moment after the pawn steps off.
    /// </summary>
    public partial class RagdollPawn
    {
        float floorSlipUntil = -1f;   // the fixed time the floor's slip runs out

        public bool FloorSlip(float seconds)
        {
            if (seconds <= 0f) return false;
            floorSlipUntil = Mathf.Max(floorSlipUntil, Time.fixedTime + seconds);
            return true;
        }

        /// <summary>Whether a slippery floor is under the pawn's feet now (for readouts and checks).</summary>
        public bool OnSlipperyFloor => Time.fixedTime < floorSlipUntil;

        /// <summary>How much speeding up, stopping and turning take on a slippery floor: the same as 미끌미끌's.</summary>
        float FloorSlipAccelScale => OnSlipperyFloor
            ? PawnRushCcTuning.Felt(Cc4.Slippery, CcParams != null ? Mathf.Clamp(CcParams.ccSlipAccel, 0.02f, 1f) : 0.2f)
            : 1f;
    }
}
