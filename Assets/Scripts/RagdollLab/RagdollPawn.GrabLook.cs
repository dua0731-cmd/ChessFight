using UnityEngine;

namespace ChessFight.RagdollLab
{
    // R1155 (12-26): how a grab LOOKS. A teammate, with a picture of a pawn and one of a knight: "폰 이외의 기물들 잡기 모션이 팔이
    // 제대로 안 뻗어지는데"; dy: "적을 붙잡을 때 팔이 적에 닿아있는게 아니라 너무 공중에 떠있는 모습". What RagdollVisualSync needs to know for it,
    // on the PC that simulates the pawn and on the ones that draw its puppet. Read only: no physics, nothing new on the wire.
    public partial class RagdollPawn
    {
        // A puppet's snapshot says that a hand holds something, not that both only reach for it. The arms' own bodies tell:
        // reaching, both point ahead of the chest side by side (ReachPose); running, one goes back as the other comes forward,
        // and in a jump they are thrown up and apart. ReachAhead: how much of an arm's direction is ahead; ReachApart: aside.
        const float ReachAhead = 0.6f, ReachApart = 0.3f;

        bool reachPosed;   // this step's pose holds both arms out for a grab (Pose)

        /// <summary>
        /// Both arms go out to take hold of something, or a hand has hold of it: a piece's drawn arms then go where their bodies
        /// are instead of being calmed (R145). Not in Sword Fight, which poses its own arms (PoseOverride): there as it was.
        /// </summary>
        public bool ArmsReach
        {
            get
            {
                if (PoseOverride != null) return Grabbing;
                if (!NetworkPuppet) return Grabbing || reachPosed;
                if (netGrabbing) return true;
                return State == PawnState.Active && hookPhase <= HookPhase.Held && SkillStage == SkillStage.None && !PlanBusy
                       && lassoPhase == LassoPhase.None && cordPhase == CordPhase.None && chainPhase == ChainPhase.None && !SkillBound
                       && ReachesAhead(BodyId.ArmL, -1f) && ReachesAhead(BodyId.ArmR, 1f);
            }
        }

        bool ReachesAhead(BodyId arm, float side)
        {
            Vector3 way = bodies[(int)BodyId.Chest].transform.InverseTransformDirection(
                (bodies[(int)arm + 1].transform.position - bodies[(int)arm].transform.position).normalized);
            return way.z > ReachAhead && way.x * side < ReachApart;
        }

        /// <summary>
        /// The pawn that this one holds, and by which hand (0 left, 1 right): <paramref name="was"/> for as long as that one holds it, else the
        /// one that does. A puppet has no joints in its hands: the pair is the one that the grab HUD finds (NearestHeld), by the palm that is
        /// nearest, and it stays with the first hand, and with the first pawn (<paramref name="last"/>) until another one is clearly nearer.
        /// Null in Sword Fight, on a wall, and for one that lies.
        /// </summary>
        internal RagdollPawn GripOf(int was, RagdollPawn last, out int hand)
        {
            hand = 0;
            if (PoseOverride != null || Climbing || State == PawnState.Ragdoll) return null;
            if (NetworkPuppet)
            {
                if (!netGrabbing) return null;
                bool found = NearestHeld(this, out Vector3 grip, out RagdollPawn near);
                if (was >= 0 && last != null && last != near && last.isActiveAndEnabled && last.BeingHeld)
                {
                    float far = Mathf.Min(last.NearestBody(Palm(0)), last.NearestBody(Palm(1)));
                    if (far < GripKept && (!found || near.NearestBody(grip) > far - GripNearer)) { near = last; found = true; }
                }
                if (!found) return null;
                hand = was >= 0 ? was : (Palm(0) - grip).sqrMagnitude <= (Palm(1) - grip).sqrMagnitude ? 0 : 1;
                return near;
            }
            RagdollPawn left = PawnIn(handL), right = PawnIn(handR);
            hand = was == 1 && right != null ? 1 : was == 0 && left != null ? 0 : left != null ? 0 : 1;
            return hand == 0 ? left : right;
        }

        const float GripKept = 1.1f, GripNearer = 0.2f;   // m

        RagdollPawn PawnIn(PawnHand hand) =>
            hand.IsHolding && hand.HeldCollider != null && ColliderOwner.TryGetValue(hand.HeldCollider, out var held) && held != this ? held : null;
    }
}
