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

        Joint joint;                 // the grip: fixed where the hand touched; on a pawn, a pivot on the chest once HoldAt has placed it
        bool pivots;                 // it is that pivot
        ConfigurableJoint own;       // the hand's own joint, on its arm: never a grip
        float regrabCooldown;
        readonly Collider[] buffer = new Collider[24];
        readonly System.Collections.Generic.List<Joint> grips = new System.Collections.Generic.List<Joint>();

        void Awake() => own = GetComponent<ConfigurableJoint>();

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
            if (pivots && joint == null) OnJointBreak(0f);   // it broke on the chest, which says nothing to this hand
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
                if (onPawn) victim.NotifyHeld(owner, owner.HeldPart(this));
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
                // R1155 (12-28): nor does one that is out of breath take hold of anybody.
                if (RagdollPawn.ColliderOwner.TryGetValue(col, out var other)
                    && (other.GrabImmune || owner.PawnRushTeammate(other) || owner.SkillCannotGrab(other) || owner.TooTiredFor(other))) continue;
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
            pivots = false;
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

        /// <summary>The grip is a pivot at a place given by <see cref="HoldAt"/>, and it does the holding.</summary>
        public bool Pivots => joint != null && pivots;

        /// <summary>Where it holds (world).</summary>
        public Vector3 Pivot => joint.connectedBody.transform.TransformPoint(joint.connectedAnchor);

        /// <summary>The same in the space of the body that is held.</summary>
        public Vector3 HeldAt => joint.connectedAnchor;

        /// <summary>
        /// The grip on a pawn is at this place from now on, given in the space of the holder's own body <paramref name="by"/> and in that of the
        /// body of the held one that is there: what is held hangs on that point and turns about it (held back by gripTwist), instead of being
        /// welded to this hand by whatever part, and however turned, it was when the hand first touched it. The two places are one point as the
        /// bodies are now, so nothing is pulled anywhere. The point is on the chest and not on this hand: an arm is a stub that is drawn as
        /// long as it is, from a shoulder that goes with the chest, and what it holds has to stay where such an arm reaches.
        /// </summary>
        public void HoldAt(Rigidbody by, Vector3 inBy, Rigidbody part, Collider skin, Vector3 inHeld, RagdollParams p)
        {
            if (joint == null || part == null) return;
            var grip = by.gameObject.AddComponent<ConfigurableJoint>();
            grip.autoConfigureConnectedAnchor = false;
            grip.connectedBody = part;
            grip.anchor = inBy;
            grip.connectedAnchor = inHeld;
            // A little give: two skirts that jam against each other press on the grip and do not tear it.
            grip.xMotion = grip.yMotion = grip.zMotion = ConfigurableJointMotion.Limited;
            grip.linearLimit = new SoftJointLimit { limit = 0.001f };
            grip.linearLimitSpring = new SoftJointLimitSpring { spring = p.gripStiff, damper = p.gripStiff * 0.02f };
            grip.angularXMotion = grip.angularYMotion = grip.angularZMotion = ConfigurableJointMotion.Free;
            // Its X is up: what is held turns about in the hand as it likes (Slide keeps the place between the two), and is kept from tilting.
            grip.axis = by.transform.InverseTransformDirection(Vector3.up);
            grip.secondaryAxis = by.transform.InverseTransformDirection(Vector3.Cross(Vector3.up, by.transform.forward));
            grip.rotationDriveMode = RotationDriveMode.XYAndZ;
            grip.enableCollision = true;
            Replace(grip, part, skin, p);
            pivots = true;
            Twist(p, 1f);
        }

        /// <summary>The place on the held one goes to this one (in the space of its body), no farther than <paramref name="most"/> m at once.</summary>
        public void Slide(Vector3 inHeld, float most)
        {
            if (Pivots) joint.connectedAnchor = Vector3.MoveTowards(joint.connectedAnchor, inHeld, most);
        }

        /// <summary>How hard the hand keeps what it holds from turning in it: all of gripTwist, or a share of it for one that only hangs there.</summary>
        public void Twist(RagdollParams p, float share)
        {
            if (!pivots || !(joint is ConfigurableJoint grip)) return;
            var drive = new JointDrive
            {
                positionSpring = p.gripTwist * share,
                positionDamper = p.gripTwistDamp,
                maximumForce = float.MaxValue,
            };
            grip.angularYZDrive = drive;
            drive.positionSpring = 0f;
            grip.angularXDrive = drive;
        }

        /// <summary>The other hand of one whose grip <see cref="Pivots"/>: it lies on the one held and carries nothing.</summary>
        public void Lie(RagdollParams p)
        {
            if (joint == null || pivots || !(joint is FixedJoint)) return;
            var grip = gameObject.AddComponent<ConfigurableJoint>();   // every motion of it is free
            grip.connectedBody = HeldBody;
            Replace(grip, HeldBody, HeldCollider, p);
        }

        void Replace(ConfigurableJoint grip, Rigidbody part, Collider skin, RagdollParams p)
        {
            grip.breakForce = grip.breakTorque = p.pawnGrabBreakForce;
            grip.enablePreprocessing = false;
            Drop(joint);
            joint = grip;
            HeldBody = part;
            if (skin != null) HeldCollider = skin;
        }

        public void Release(float cooldown = 0f)
        {
            Collider held = IsHolding ? HeldCollider : null;
            DropGrips();
            joint = null;
            pivots = false;
            HeldCollider = null;
            HeldBody = null;
            HoldingLedge = false;
            if (cooldown > 0f) regrabCooldown = cooldown;
            if (held != null && RagdollPawn.ColliderOwner.TryGetValue(held, out var victim) && victim != owner) victim.NotifyLetGo(owner);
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
                if (grip != own) Drop(grip);
            grips.Clear();
            if (joint != null) Drop(joint);   // the one on the chest (HoldAt)
        }

        static void Drop(Joint grip)
        {
            if (PhysicsCallbackDepth > 0) Destroy(grip);
            else DestroyImmediate(grip);
        }

        void OnJointBreak(float breakForce)
        {
            joint = null;
            pivots = false;
            HeldCollider = null;
            HeldBody = null;
            HoldingLedge = false;
            regrabCooldown = 0.6f;
        }
    }
}
