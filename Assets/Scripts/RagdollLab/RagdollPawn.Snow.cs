using System;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>A pawn's part in the snowball fight (R1159). The practice yard gives one to every pawn in it (YardSnow); a pawn
    /// without one, everywhere else, has nothing to do with snow.</summary>
    public sealed class SnowPlay
    {
        /// <summary>What the hands are doing: stepped here by the PC that simulates the pawn (RagdollPawn.UpdateSnow), set from
        /// that PC's word on every other one (YardNet).</summary>
        public SnowHands Hands;
        /// <summary>The snow key is held, and the point in the world its player throws at.</summary>
        public bool Key;
        public Vector3 Aim;
        /// <summary>Whether the pawn stands where there is snow to take up.</summary>
        public Func<RagdollPawn, bool> OnSnow;
        /// <summary>A step that brought something about, on the PC that simulates the pawn, during its physics step.</summary>
        public Action<RagdollPawn, SnowStep> Happened;
    }

    /// <summary>
    /// A pawn's hands in the snow (R1159; user 12-24: "눈을 뭉쳐가지고 눈싸움도 하고"): the snow key held bows it down for a handful
    /// and pats it round in front of the chest, at a walk; the ball is carried beside the head, the left click throws it where
    /// its player looks instead of the dive, and the snow key held again works a stone into it (SnowRules has the times). The
    /// hands do it only when they are the pawn's own: a hit that floors it, a grab, a skill, a wall or the water and the ball
    /// falls apart.
    /// </summary>
    public partial class RagdollPawn
    {
        public SnowPlay Snow;
        bool snowFaced;

        /// <summary>How fast the body turns to where it throws (degrees a second).</summary>
        const float SnowTurn = 1440f;

        void UpdateSnow(float dt)
        {
            var snow = Snow;
            if (snow == null) return;
            bool free = State == PawnState.Active && !Climbing && !Floating && !Diving && rope == null && !Squashed
                        && skillStage == SkillStage.None && !Grabbing && !BeingHeld && !OuterFlying;
            bool click = false;
            if (free && snow.Hands.TakesClick)
            {
                click = input.shove;
                input.shove = false;   // a throw, not the pawn's dive
            }
            bool key = snow.Key && !Staggered;
            bool taking = key && (snow.Hands.Phase == SnowPhase.Empty || snow.Hands.Phase == SnowPhase.Packing);
            bool onSnow = taking && (Grounded || coyote > 0f) && snow.OnSnow != null && snow.OnSnow(this);
            var step = snow.Hands.Step(dt, key, click, onSnow, free);
            if (snow.Hands.Kneading)
            {
                // Bent over the snow it goes at a walk, and its hands are taken.
                input.move = Vector3.ClampMagnitude(input.move, SnowRules.KneadingWalk);
                input.sprint = input.jump = input.grab = false;
            }
            bool throwing = snow.Hands.Phase == SnowPhase.Throwing;
            if (throwing)
            {
                FaceHold = Flat(snow.Aim - bodies[0].position);
                FaceHoldRate = SnowTurn;
            }
            else if (snowFaced) FaceHoldRate = 0f;
            snowFaced = throwing;
            if (step != SnowStep.None) snow.Happened?.Invoke(this, step);
        }

        // The arm that throws, over the shoulder: seconds since the click and where it points (the chest's frame: right, up,
        // forward). The ball leaves at SnowRules.ReleaseSeconds, between the top and the front.
        static readonly float[] ThrowAt = { 0f, 0.05f, 0.09f, 0.13f, 0.21f };
        static readonly Vector3[] ThrowArm =
        {
            new Vector3(.6f, .72f, -.05f), new Vector3(.5f, .7f, -.65f), new Vector3(.4f, .95f, .1f), new Vector3(.12f, .3f, 1f), new Vector3(-.35f, -.5f, .7f),
        };

        void SnowPose(ref Quaternion armL, ref Quaternion armR, ref Quaternion chest, ref Quaternion head)
        {
            if (Snow == null || Snow.Hands.Phase == SnowPhase.Empty) return;
            if (State != PawnState.Active || Climbing || Floating || Diving || struggleTimer > 0f) return;
            float t = Snow.Hands.Since;
            switch (Snow.Hands.Phase)
            {
                case SnowPhase.Packing:
                {
                    // Down for a handful, up again, then patting it round.
                    float bow = Smooth(Mathf.Clamp01(t / 0.13f)) * (1f - Smooth(Mathf.Clamp01((t - 0.2f) / 0.14f)));
                    KneadPose(t, ref armL, ref armR, ref chest);
                    Quaternion reachL = ArmAlong(true, new Vector3(-.15f, -.75f, .65f)), reachR = ArmAlong(false, new Vector3(.15f, -.75f, .65f));
                    armL = Quaternion.Slerp(armL, reachL, bow);
                    armR = Quaternion.Slerp(armR, reachR, bow);
                    chest *= Quaternion.Euler(46f * bow, 0f, 0f);
                    head *= Quaternion.Euler(10f * bow + 8f, 0f, 0f);
                    break;
                }
                case SnowPhase.Hiding:
                    // The same ball again, longer than it needs, with a look over each shoulder: that is all there is to see of it.
                    KneadPose(t, ref armL, ref armR, ref chest);
                    head *= Quaternion.Euler(0f, 24f * Mathf.Sin(t * 7f) * Mathf.Clamp01(t / 0.15f), 0f);
                    break;
                case SnowPhase.Ball:
                    if (!input.grab) armR = Quaternion.Slerp(armR, ArmAlong(false, ThrowArm[0]), 0.85f * Smooth(Mathf.Clamp01(t / 0.16f)));
                    break;
                case SnowPhase.Throwing:
                {
                    float over = Smooth(Mathf.Clamp01((t - 0.21f) / (SnowRules.ThrowSeconds - 0.21f)));   // back to the run
                    int k = 1;
                    while (k < ThrowAt.Length - 1 && t > ThrowAt[k]) k++;
                    float part = Mathf.Clamp01((t - ThrowAt[k - 1]) / (ThrowAt[k] - ThrowAt[k - 1]));
                    armR = Quaternion.Slerp(ArmAlong(false, Vector3.Slerp(ThrowArm[k - 1], ThrowArm[k], part)), armR, over);
                    // The left arm out in front to aim, then back past the side as the shoulders come round.
                    float swing = Smooth(Mathf.Clamp01((t - 0.05f) / 0.09f));
                    armL = Quaternion.Slerp(ArmAlong(true, Vector3.Slerp(new Vector3(-.35f, .15f, .9f), new Vector3(-.8f, -.35f, -.4f), swing)), armL, over);
                    float back = Smooth(Mathf.Clamp01(t / 0.05f)) * (1f - swing);
                    Quaternion twist = Quaternion.Euler(-8f * back + 18f * swing, 22f * back - 26f * swing, 0f);
                    chest *= Quaternion.Slerp(twist, Quaternion.identity, over);
                    head *= Quaternion.Slerp(Quaternion.Euler(-9f * swing, -18f * back + 20f * swing, 0f), Quaternion.identity, over);
                    break;
                }
            }
        }

        // Both hands round a ball in front of the chest, patting it by turns.
        static void KneadPose(float t, ref Quaternion armL, ref Quaternion armR, ref Quaternion chest)
        {
            float pat = Mathf.Sin(t * 34f);
            armR = ArmAlong(false, new Vector3(-.25f - .15f * pat, .12f + .14f * pat, 1f));
            armL = ArmAlong(true, new Vector3(.25f - .15f * pat, .12f - .14f * pat, 1f));
            chest *= Quaternion.Euler(8f, 0f, 3f * pat);
        }
    }
}
