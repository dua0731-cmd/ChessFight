using ChessFight.Gameplay;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// The royal eagle for the practice yard (R870, YardEagle): the skeleton, the wing beat, the fold, the face and the
    /// gestures are EagleBody's (R1151: one for the yard, the course eagles and the tutorial's opening), and this adds the
    /// rider: a pawn sat astride the back (Ride), as in the opening - thighs round the body, shins down its sides, hands on
    /// the neck feathers - teleported there every frame (the pawn's own keys are off meanwhile).
    /// </summary>
    public sealed class EagleRig : EagleBody
    {
        public EagleRig(Transform model) : base(model) { }

        // ------------------------------------------------------------------ the rider

        readonly YardRiderPose rider = new YardRiderPose();

        /// <summary>
        /// Sits `pawn` astride the back (TutorialIntro.Seat and PoseRider): the pawn is teleported onto the seat facing
        /// the heading, then each body part is turned from its bind pose down the pawn's own chain (hips, chest, head,
        /// arms, legs) about its joint - thighs spread round the body with the knees forward, shins down its sides, leaning
        /// into the wind with both hands out on the neck feathers. lean: forward (degrees); arms: the upper arms' swing
        /// (-72 ahead on the neck, -165 up in the air); flail 0..1; look: the head's turn; drop: m into the seat.
        /// </summary>
        public void Ride(RagdollPawn pawn, float lean, float arms, float flail, float look, float drop, Vector3 offset = default)
        {
            if (pawn == null || !Whole) return;
            rider.Sit(pawn, Body, Seat(drop) + offset, lean, arms, flail, look);
        }
    }

    // The same joint pivots drive both the eagle rider and the ground and water riders.
    sealed class YardRiderPose
    {
        readonly Vector3[] bindAt = new Vector3[RagdollPawn.Count], pivot = new Vector3[RagdollPawn.Count], nowAt = new Vector3[RagdollPawn.Count];
        readonly Quaternion[] bindTurn = new Quaternion[RagdollPawn.Count], turned = new Quaternion[RagdollPawn.Count];

        public void Sit(RagdollPawn pawn, Quaternion body, Vector3 seat, float lean, float arms, float flail, float look)
        {
            Vector3 heading = body * Vector3.forward;
            heading.y = 0f;
            heading = heading.sqrMagnitude > 1e-4f ? heading.normalized : Vector3.forward;
            pawn.Teleport(seat, heading);
            // The pawn leans and banks with the eagle under it, most of the way.
            Quaternion tilt = Quaternion.Slerp(Quaternion.identity, body * Quaternion.Inverse(Quaternion.LookRotation(heading, Vector3.up)), 0.8f);

            var bodies = pawn.bodies;
            var joints = pawn.joints;
            Vector3 right = Vector3.Cross(Vector3.up, heading);
            for (int i = 0; i < RagdollPawn.Count; i++)
            {
                if (bodies[i] == null) return;
                var t = bodies[i].transform;
                bindAt[i] = t.position;
                bindTurn[i] = t.rotation;
                pivot[i] = i > 0 && joints[i] != null ? t.TransformPoint(joints[i].anchor) : bindAt[i];
            }
            float time = Time.time;
            Quaternion Forward(float degrees) => Quaternion.AngleAxis(degrees, right);
            for (int i = 0; i < RagdollPawn.Count; i++)
            {
                float out_ = Mathf.Sign(Vector3.Dot(pivot[i] - bindAt[0], right));       // +1: the right side's limb
                float swing = flail * 28f * Mathf.Sin(time * 17f + i * 1.7f);
                Quaternion local;
                switch (i)
                {
                    case 0: local = Forward(lean * 0.4f); break;                                                    // hips
                    case 1: local = Forward(lean * 0.6f + 8f); break;                                                // chest
                    case 2: local = Quaternion.AngleAxis(look, Vector3.up) * Forward(-lean - 6f); break;            // head: level
                    case 3: case 5: local = Quaternion.AngleAxis(-out_ * 10f, Vector3.up) * Forward(arms + swing); break;   // upper arms
                    case 4: case 6: local = Forward(-16f + swing * 0.5f); break;                                     // hands
                    case 7: case 9: local = Quaternion.AngleAxis(out_ * 55f, heading) * Forward(-38f + swing * 0.3f); break;   // thighs astride
                    default: local = Quaternion.AngleAxis(-out_ * 35f, heading) * Forward(48f); break;              // shins down the sides
                }
                int parent = RagdollPawn.ParentOf[i];
                turned[i] = parent < 0 ? tilt * local : turned[parent] * local;
                Vector3 joint = parent < 0 ? seat : nowAt[parent] + turned[parent] * (pivot[i] - bindAt[parent]);
                nowAt[i] = joint + turned[i] * (bindAt[i] - pivot[i]);
                Quaternion turn = turned[i] * bindTurn[i];
                bodies[i].transform.SetPositionAndRotation(nowAt[i], turn);
                bodies[i].position = nowAt[i];
                bodies[i].rotation = turn;
            }
        }
    }
}
