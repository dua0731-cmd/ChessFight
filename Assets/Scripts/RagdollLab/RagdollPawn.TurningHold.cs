using ChessFight.Gameplay;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    // R1210 (user 12-27: "정문 쇠사슬 누각에서 막대를 돌리면 몸이 엄청 비틀어져"): holding a machine that turns about its own axle
    // (TurnsHolder: the capstan's bars), the pawn faces round with it. A pawn does not turn itself while it holds
    // something (Locomotion), and its hands are fixed to the bar: the bar took the arms round, the hips stayed.
    // Only where the pawn is simulated (offline, the host); the other PCs are sent the bodies.
    public partial class RagdollPawn
    {
        // 1/s: what is left between the facing and where the hands have the hips is given up at this rate. Kept, it would
        // be a pull on the bar that never ends, and a pawn standing still would turn the capstan.
        const float TurningHoldSettle = 6f;

        Rigidbody turningHeld;
        float turningHeldYaw;

        /// <summary>The facing goes round with the machine a hand holds; false (and nothing done) when none does.</summary>
        bool FaceWithTurningHold(float dt)
        {
            Rigidbody machine = TurningMachine(handL);
            if (machine == null) machine = TurningMachine(handR);
            if (machine == null)
            {
                turningHeld = null;
                return false;
            }
            float machineYaw = Heading(machine.rotation * Vector3.forward);
            if (machine != turningHeld)
            {
                turningHeld = machine;
                turningHeldYaw = machineYaw;
            }
            float yaw = Heading(facing) + Mathf.DeltaAngle(turningHeldYaw, machineYaw);
            turningHeldYaw = machineYaw;
            Vector3 front = Flat(bodies[0].rotation * Vector3.forward);
            if (front.sqrMagnitude > 0.05f)
                yaw = Mathf.LerpAngle(yaw, Heading(front), 1f - Mathf.Exp(-TurningHoldSettle * dt));
            facing = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            return true;
        }

        static Rigidbody TurningMachine(PawnHand hand) =>
            hand != null && hand.IsHolding && hand.HeldBody != null && hand.HeldBody.TryGetComponent<TurnsHolder>(out _) ? hand.HeldBody : null;

        static float Heading(Vector3 way) => Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg;
    }
}
