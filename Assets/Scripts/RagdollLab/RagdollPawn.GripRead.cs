using UnityEngine;

namespace ChessFight.RagdollLab
{
    // R642 (승규 님 11-14, "잡혔다는 것에 대한 UX/UI 추가"): who has whom by a hand, and where the hand is, for the
    // Pawn Rush grab HUD (GripHudGui). Read only, nothing new on the wire.
    //   - The PC that simulates a pawn knows it exactly: its hand's joint and the held pawn (NotifyHeld).
    //   - A client's pawns are puppets: the snapshot carries only "this pawn holds something" (grabbing) and
    //     "a hand has this pawn" (held), so the pair is matched by distance: a grabbing pawn's palm right on a held
    //     pawn's body. Every pose is rebuilt from the same snapshot, so every PC finds the same pair.
    public partial class RagdollPawn
    {
        // How close a puppet's palm must be to a body of the held pawn to count as its hand (m, palm centre to
        // body origin: a chest or a thigh is about 0.3 m from its own origin to its skin). One that is over hangs on the hand by
        // the top of its head, a crown's length away from any of its bodies' origins (R1155: 0.88 m at the most, of all pieces).
        const float GripMatch = 0.55f, GripMatchOver = 0.95f;
        float GripReach => Mathf.Lerp(GripMatch, GripMatchOver, Mathf.InverseLerp(15f, 45f, HipsTilt));

        bool netGrabbing;   // a puppet's "a hand holds something" off the wire (pose.grabbing)

        /// <summary>
        /// R664 (승규 님 11-15, two pawns of one team stuck together with the grip ring on one): in Pawn Rush a hand never
        /// takes hold of a teammate. PawnHand skips them where the hand picks what to grab, on the PC that simulates the
        /// pawn (the host online), so there is no grip, no "held" on the wire and no HUD; the HUD's own pairing below skips
        /// them too. A pawn with no side (a lab dummy) stays everyone's enemy (Teams.AreEnemies); other modes are untouched.
        /// </summary>
        public bool PawnRushTeammate(RagdollPawn other) =>
            other != null && other != this && (PawnRushPhysics != null || ChessFight.Gameplay.CourseSkills.PawnRush)
            && !ChessFight.Gameplay.Teams.AreEnemies(team, other.team);

        /// <summary>
        /// R1235 (user 12-30: "팀원은 다이빙으로 안 넘어지게 하는게 나을듯(트롤방지)"): a dive never floors a Pawn Rush teammate. In the
        /// practice yard nobody has a team - the colours there are looks, and most stand in the same one - so dives floor there as ever.
        /// </summary>
        bool DiveSpares(RagdollPawn other) => PawnRushTeammate(other) && PracticeYardCourse.Current == null;

        Vector3 Palm(int slot) =>
            bodies[(int)(slot == 0 ? BodyId.HandL : BodyId.HandR)].transform.TransformPoint(palmLocal[slot]);

        /// <summary>One of this pawn's hands is on another pawn; <paramref name="grip"/> is that palm.</summary>
        public bool HoldingPawn(out Vector3 grip)
        {
            grip = default;
            if (NetworkPuppet)
            {
                if (!netGrabbing) return false;
                return NearestHeld(this, out grip, out _);
            }
            for (int slot = 0; slot < 2; slot++)
            {
                var hand = slot == 0 ? handL : handR;
                if (hand == null || !hand.IsHolding || hand.HeldCollider == null) continue;
                if (!ColliderOwner.TryGetValue(hand.HeldCollider, out var victim) || victim == this) continue;
                grip = hand.Center;
                return true;
            }
            return false;
        }

        /// <summary>Another pawn's hand is on this one; <paramref name="grip"/> is that palm.</summary>
        public bool HeldGrip(out Vector3 grip)
        {
            grip = default;
            if (!BeingHeld) return false;
            if (!NetworkPuppet && holder != null)
            {
                for (int slot = 0; slot < 2; slot++)
                {
                    var hand = slot == 0 ? holder.handL : holder.handR;
                    if (hand == null || !hand.IsHolding || hand.HeldCollider == null) continue;
                    if (ColliderOwner.TryGetValue(hand.HeldCollider, out var victim) && victim == this)
                    {
                        grip = hand.Center;
                        return true;
                    }
                }
            }
            // A puppet (or a captor that has just let go this frame): the nearest grabbing palm on this body.
            float best = GripReach;
            bool found = false;
            foreach (var other in All)
            {
                if (other == null || other == this || !other.GrabbingAnything || PawnRushTeammate(other)) continue;
                for (int slot = 0; slot < 2; slot++)
                {
                    Vector3 palm = other.Palm(slot);
                    float d = NearestBody(palm);
                    if (d < best) { best = d; grip = palm; found = true; }
                }
            }
            return found;
        }

        bool GrabbingAnything => NetworkPuppet ? netGrabbing : Grabbing;

        // The held pawn a grabbing puppet's palm is on (for HoldingPawn on a client).
        static bool NearestHeld(RagdollPawn captor, out Vector3 grip, out RagdollPawn victim)
        {
            grip = default;
            victim = null;
            float best = float.MaxValue;
            foreach (var other in All)
            {
                if (other == null || other == captor || !other.BeingHeld || captor.PawnRushTeammate(other)) continue;
                for (int slot = 0; slot < 2; slot++)
                {
                    Vector3 palm = captor.Palm(slot);
                    float d = other.NearestBody(palm);
                    if (d < best && d < other.GripReach) { best = d; grip = palm; victim = other; }
                }
            }
            return victim != null;
        }

        float NearestBody(Vector3 point)
        {
            float best = float.MaxValue;
            for (int i = 0; i < Count; i++)
            {
                if (bodies[i] == null) continue;
                float d = (bodies[i].transform.position - point).magnitude;
                if (d < best) best = d;
            }
            return best;
        }
    }
}
