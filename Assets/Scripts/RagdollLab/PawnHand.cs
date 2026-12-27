using ChessFight.Gameplay;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// One independent grabbing hand. While grab is held it looks for the nearest collider within
    /// grabRadius, the puppet reaches toward it, and a FixedJoint attaches on contact.
    /// </summary>
    public class PawnHand : MonoBehaviour
    {
        public RagdollPawn owner;
        public Rigidbody body;
        public SphereCollider palm;

        FixedJoint joint;
        float regrabCooldown;
        readonly Collider[] buffer = new Collider[24];
        readonly System.Collections.Generic.List<FixedJoint> grips = new System.Collections.Generic.List<FixedJoint>();

        /// <summary>
        /// Above zero while a physics callback runs (RagdollBodyPart's collision messages). Unity refuses
        /// DestroyImmediate there: it logs an error and leaves the joint where it is, still holding, with
        /// nothing tracking it any more. A pawn knocked down by a landing kept its grip on a crate that way,
        /// grabbed it again with a second joint when it got up, and after a respawn the forgotten joint
        /// yanked it back across the map (found by the Queen of the Hill water check).
        /// </summary>
        public static int PhysicsCallbackDepth;

        /// <summary>A grip within this distance below an obstacle's top counts as a ledge (generous: short arms).</summary>
        public const float LedgeDepth = 0.4f;

        public bool IsHolding => joint != null;
        public bool HoldingLedge { get; private set; }
        public Collider HeldCollider { get; private set; }
        public Rigidbody HeldBody { get; private set; }
        public bool HasReach { get; private set; }

        /// <summary>Physics time the current grip took hold (R1006: how old a grip on a pawn is, for a clash).</summary>
        public float AttachedAt { get; private set; }

        /// <summary>Surface direction at the grip, pointing from the surface toward the palm.
        /// Near-vertical y means a floor or a ceiling; near-zero y means a wall worth climbing.</summary>
        public Vector3 GripNormal { get; private set; } = Vector3.up;
        public Vector3 ReachPoint { get; private set; }
        public Vector3 Center => palm.transform.TransformPoint(palm.center);
        public float Radius => palm.radius * Mathf.Abs(palm.transform.lossyScale.x);

        public void Tick(bool want, RagdollParams p, float dt, bool wallOk = false)
        {
            regrabCooldown -= dt;
            HasReach = false;
            if (!want)
            {
                Release();
                return;
            }
            if (IsHolding)
            {
                if (HeldCollider == null || !HeldCollider.enabled)
                {
                    Release();
                    return;
                }
                bool onPawn = RagdollPawn.ColliderOwner.TryGetValue(HeldCollider, out var victim) && victim != owner;
                // R664: a grip on a Pawn Rush teammate (one taken before the sides were set) lets go at once.
                if (onPawn && owner.PawnRushTeammate(victim))
                {
                    Release();
                    return;
                }
                float limit = onPawn ? p.pawnGrabBreakForce : p.grabBreakForce;
                if (!Mathf.Approximately(joint.breakForce, limit))
                {
                    joint.breakForce = limit;
                    joint.breakTorque = limit;
                }
                // Tell the victim who has them and by which body, so a thrash can be aimed at the grip.
                if (onPawn) victim.NotifyHeld(owner, HeldCollider);
                return;
            }
            if (regrabCooldown > 0f) return;

            Vector3 center = Center;
            float radius = Radius;
            // While rising, walls only catch at the ledge, so a jump can reach the top edge.
            // Climbing is the one case where a hand SHOULD catch a flat wall while moving up.
            bool rising = !wallOk && owner.Hips.linearVelocity.y > 0.5f;
            int n = Physics.OverlapSphereNonAlloc(center, p.grabRadius, buffer, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            Collider bestCollider = null;
            Vector3 bestPoint = center;
            for (int i = 0; i < n; i++)
            {
                var col = buffer[i];
                if (owner.Owns(col) || owner.PassesThrough(col)) continue;
                // A pawn that has just thrashed free cannot be grabbed straight back.
                // R664: and a Pawn Rush teammate is never taken hold of (nor reached for).
                // JY-skill-lab: nor does a ghost (the opposite-coloured bishop) take hold of an enemy.
                if (RagdollPawn.ColliderOwner.TryGetValue(col, out var other)
                    && (other.GrabImmune || owner.PawnRushTeammate(other) || owner.SkillCannotGrab(other))) continue;
                // R1006: the first grab wins. A pawn never takes hold of the one holding it - its way out is the
                // struggle. Only a grip still younger than grabClashWindow at the moment this hand touches is a
                // clash: both grips bounce off (RagdollPawn.GrabClash).
                if (other != null && other != owner)
                {
                    float age = other.GripAgeOn(owner);
                    if (age >= 0f)
                    {
                        if (age < p.grabClashWindow
                            && Vector3.Distance(col.ClosestPoint(center), center) - radius <= p.grabContactDistance)
                        {
                            owner.GrabClash(other);
                            return;
                        }
                        continue;
                    }
                }
                if (col is MeshCollider mesh && !mesh.convex) continue;
                // An unclimbable wall or railing cannot be gripped either, or a hang-and-vault would climb it.
                if (IsEnvironment(col) && NoClimbSurface.Blocks(col)) continue;
                Vector3 point = col.ClosestPoint(center);
                if (IsEnvironment(col) && (rising && !IsLedge(col, point) || owner.OwnFloor(col, point, center))) continue;
                float d = Vector3.Distance(point, center) - radius;
                if (d >= best) continue;
                best = d;
                bestCollider = col;
                bestPoint = point;
            }
            if (bestCollider == null) return;
            HasReach = true;
            ReachPoint = bestPoint;
            if (best <= p.grabContactDistance) Attach(bestCollider, bestPoint, p);
        }

        static bool IsEnvironment(Collider c) =>
            !RagdollPawn.ColliderOwner.ContainsKey(c) && (c.attachedRigidbody == null || c.attachedRigidbody.isKinematic);

        static bool IsLedge(Collider c, Vector3 point) => c.bounds.max.y - point.y < LedgeDepth;

        void Attach(Collider target, Vector3 point, RagdollParams p)
        {
            DropGrips();   // one grip per hand, ever
            joint = gameObject.AddComponent<FixedJoint>();
            joint.connectedBody = target.attachedRigidbody;
            bool grabbedPawn = RagdollPawn.ColliderOwner.ContainsKey(target);
            joint.breakForce = grabbedPawn ? p.pawnGrabBreakForce : p.grabBreakForce;
            joint.breakTorque = joint.breakForce;
            joint.enablePreprocessing = false;
            joint.enableCollision = false;
            HeldCollider = target;
            HeldBody = target.attachedRigidbody;
            AttachedAt = Time.fixedTime;
            // A grab-only thing (R128) is held, never hung from: no vault over a statue or a cart.
            HoldingLedge = IsEnvironment(target) && IsLedge(target, point) && !GrabOnlySurface.Marks(target);
            Vector3 away = Center - point;
            GripNormal = away.sqrMagnitude > 1e-6f ? away.normalized : Vector3.up;
        }

        public void Release(float cooldown = 0f)
        {
            DropGrips();
            joint = null;
            HeldCollider = null;
            HeldBody = null;
            HoldingLedge = false;
            if (cooldown > 0f) regrabCooldown = cooldown;
        }

        /// <summary>
        /// Every grab joint on this hand goes, not only the tracked one, so no grip is ever left behind.
        /// Immediately where Unity allows it, so the grip is gone before the next physics step of this
        /// frame; inside a physics callback at the end of the frame instead (the pawn is limp by then and
        /// cannot grab again, so there is no second joint to confuse with it).
        /// </summary>
        void DropGrips()
        {
            GetComponents(grips);
            foreach (var grip in grips)
            {
                if (PhysicsCallbackDepth > 0) Destroy(grip);
                else DestroyImmediate(grip);
            }
            grips.Clear();
        }

        void OnJointBreak(float breakForce)
        {
            joint = null;
            HeldCollider = null;
            HeldBody = null;
            HoldingLedge = false;
            regrabCooldown = 0.6f;
        }
    }
}
