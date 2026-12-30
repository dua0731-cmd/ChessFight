using ChessFight.Gameplay;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// R1123: carried through the air by a machine (IMachineCarry: the royal jewel workshop's lights and claws) - the outer
    /// flight the Sword Fight skills already use (Fly / EndFlight), so a light carries a pawn like a skill does, with no
    /// teleport. While carried the machine reads the player's move, sprint (spending stamina as a sprint on foot does) and
    /// left click.
    /// </summary>
    public partial class RagdollPawn : IMachineCarry, ISoftLanding
    {
        public bool Carry(Vector3 hips, Vector3 velocity, Vector3 facing, float lean)
        {
            if (NetworkPuppet) return false;
            Face(facing);
            Fly(hips, velocity, lean);
            return true;
        }

        public void Drop(Vector3 velocity) => EndFlight(velocity);

        float softTimer, softCap = 1f;   // a soft landing under way (UpdateStiffness)

        public void LandSoft(float seconds, float stiffness)
        {
            if (NetworkPuppet) return;
            softTimer = Mathf.Max(softTimer, seconds);
            softCap = Mathf.Clamp(stiffness, .1f, 1f);
            Stiffness = Mathf.Min(Stiffness, softCap);   // at once: the floor is a step away
            KeepSkillLandingSafe(seconds);
        }

        // The reel of a landing (12-30, the user: "슈퍼점프가 너무 사뿐히 착지 하잖아 나는 좀 휘청거리고 그랬으면 좋겠어"): the hips'
        // balance target pitches to and fro along the way it flew and rolls a little aside, dying down, while the arms
        // windmill and a leg goes out to catch it. It stays on its feet and keeps its keys.
        float reelTimer, reelAll, reelDegrees, reelSide = 1f;
        Vector3 reelWay = Vector3.forward;
        const float ReelHz = 1.5f;   // swings to and fro a second

        public bool Reeling => reelTimer > 0f;

        public void Reel(Vector3 way, float seconds, float degrees)
        {
            if (NetworkPuppet || seconds <= 0f) return;
            way.y = 0f;
            reelWay = way.sqrMagnitude > 1e-4f ? way.normalized : facing;
            reelTimer = reelAll = seconds;
            reelDegrees = degrees;
            reelSide = -reelSide;
        }

        // 1 at first, dying down, gone smoothly at the end.
        float ReelWeight => reelTimer > 0f ? Mathf.Exp(-(reelAll - reelTimer) / .6f) * Mathf.Clamp01(reelTimer / .3f) : 0f;
        float ReelSwing => Mathf.Sin((reelAll - reelTimer) * 2f * Mathf.PI * ReelHz);

        Quaternion ReelLean()
        {
            if (reelTimer <= 0f) return Quaternion.identity;
            float w = ReelWeight, roll = reelDegrees * .5f * w * reelSide * Mathf.Sin((reelAll - reelTimer) * 2f * Mathf.PI * ReelHz * .6f);
            Vector3 aside = Vector3.Cross(Vector3.up, reelWay);
            // (about `aside` it pitches the way it flew, about that way it rolls)
            return Quaternion.AngleAxis(reelDegrees * w * ReelSwing, aside) * Quaternion.AngleAxis(roll, reelWay);
        }

        void ReelPose(ref Quaternion armL, ref Quaternion armR, ref Quaternion chest, ref Quaternion head, ref Quaternion thighL, ref Quaternion thighR)
        {
            if (reelTimer <= 0f || State == PawnState.Ragdoll || Climbing) return;
            float w = Mathf.Clamp01(ReelWeight * 1.5f), a = (reelAll - reelTimer) * 2f * Mathf.PI * 2.4f, swing = ReelSwing;
            // (local z: minus raises the left arm, plus the right one)
            armL = Quaternion.Slerp(armL, Quaternion.Euler(0f, 40f * Mathf.Sin(a), -35f - 35f * Mathf.Cos(a)), w);
            armR = Quaternion.Slerp(armR, Quaternion.Euler(0f, 40f * Mathf.Sin(a + 2f), 35f + 35f * Mathf.Cos(a + 2f)), w);
            chest *= Quaternion.Euler(18f * swing * w, 0f, 12f * reelSide * w * swing);
            head *= Quaternion.Euler(-12f * swing * w, 0f, 0f);
            thighL *= Quaternion.Euler(-35f * Mathf.Max(0f, swing) * w, 0f, 0f);
            thighR *= Quaternion.Euler(-35f * Mathf.Max(0f, -swing) * w, 0f, 0f);
        }

        public Vector3 CarryMove => input.move;

        public bool CarrySprint(float dt)
        {
            if (!input.sprint || Exhausted || stamina <= 0f) return false;
            UseStamina(P, P.sprintDrain * dt);
            return true;
        }

        public bool CarryShove => input.shove || input.shoveHeld;
    }
}
