using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;
namespace ChessFight.ProtectKing
{
    // Per-character handle, not a controller. Existing character contracts own
    // knockback and launch; no player, input, AI or win system is imported.
    public sealed class ImportedObstacleActor
    {
        static readonly Dictionary<Component, ImportedObstacleActor> actors = new Dictionary<Component, ImportedObstacleActor>();
        readonly Component owner;
        readonly ICharacterDriver driver;
        readonly IHitReceiver hits;
        readonly ILaunchable launcher;
        readonly IWindReceiver wind;
        readonly Rigidbody[] bodies;
        readonly RaycastHit[] groundHits = new RaycastHit[24];
        public GameObject gameObject => owner != null ? owner.gameObject : null;
        public bool isActiveAndEnabled => owner != null && owner.gameObject.activeInHierarchy && (!(owner is Behaviour b) || b.enabled);
        public Vector3 Position => launcher != null ? launcher.LaunchFrom : driver.FollowTarget.position;
        Rigidbody MainBody => driver.FollowTarget != null ? driver.FollowTarget.GetComponent<Rigidbody>() : null;
        public Vector3 Velocity => MainBody != null ? MainBody.linearVelocity : Vector3.zero;
        public bool CanReceiveObstacle => isActiveAndEnabled && hits != null && (MainBody == null || !MainBody.isKinematic);
        public bool Grounded => TryGetGroundCollider(out _);
        // Return the support used for grounding, rather than guessing a surface from hip position.
        public bool TryGetGroundCollider(out Collider support)
        {
            support = null;
            if (!isActiveAndEnabled || Velocity.y > 1.5f) return false;
            int n = Physics.SphereCastNonAlloc(Position + Vector3.up * .24f, .15f, Vector3.down,
                groundHits, .4f, ~0, QueryTriggerInteraction.Ignore);
            float nearest = float.PositiveInfinity;
            for (int i = 0; i < n; i++)
            {
                var hit = groundHits[i];
                if (hit.collider.transform.IsChildOf(owner.transform) || hit.normal.y <= .55f || hit.distance >= nearest) continue;
                nearest = hit.distance; support = hit.collider;
            }
            return support != null;
        }
        // The nearest support under the character, by the same cast as Grounded (the Royal Library's typewriter
        // keys read which key is under the feet; pr/2, brought to seoungtest 11-17).
        public bool TryGetGroundCollider(out Collider support)
        {
            support = null;
            if (!isActiveAndEnabled || Velocity.y > 1.5f) return false;
            int n = Physics.SphereCastNonAlloc(Position + Vector3.up * .24f, .15f, Vector3.down,
                groundHits, .4f, ~0, QueryTriggerInteraction.Ignore);
            float nearest = float.PositiveInfinity;
            for (int i = 0; i < n; i++)
            {
                var hit = groundHits[i];
                if (hit.collider.transform.IsChildOf(owner.transform) || hit.normal.y <= .55f || hit.distance >= nearest) continue;
                nearest = hit.distance; support = hit.collider;
            }
            return support != null;
        }
        ImportedObstacleActor(Component owner, ICharacterDriver driver)
        {
            this.owner=owner; this.driver=driver;
            hits=owner.GetComponent<IHitReceiver>(); launcher=owner.GetComponent<ILaunchable>(); wind=owner.GetComponent<IWindReceiver>();
            bodies=owner.GetComponentsInChildren<Rigidbody>();
        }
        public static ImportedObstacleActor Find(Collider collider)
        {
            if (collider == null) return null;
            var driver=collider.GetComponentInParent<ICharacterDriver>();
            var owner=driver as Component;
            if (owner == null) return null;
            if (!actors.TryGetValue(owner,out var actor))
            {
                if (actors.Count > 128) actors.Clear();
                actor=new ImportedObstacleActor(owner,driver); actors[owner]=actor;
            }
            return actor;
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() => actors.Clear();
        public void AddObstacleImpulse(Vector3 velocity)
        { if (CanReceiveObstacle) hits.ApplyHit(velocity,0,0,true); }
        // A hit that also knocks the character down for a while (0 = a stagger, as AddObstacleImpulse).
        // The Pawn Rush grand stair hall's rolling statues and falling chandeliers (level design v0.3 §5).
        public void AddObstacleHit(Vector3 velocity, float knockdownSeconds)
        { if (CanReceiveObstacle) hits.ApplyHit(velocity,Mathf.Max(0,knockdownSeconds),0,true); }
        public void LaunchFromObstacle(Vector3 velocity)
        {
            if (!CanReceiveObstacle) return;
            if (launcher != null) launcher.Launch(velocity);
            else hits.ApplyHit(velocity - Velocity,0,0,true);
        }
<<<<<<< HEAD
        public void LaunchWithAirControl(float upwardSpeed, float maxMoveSpeed, float acceleration)
        {
            if (!CanReceiveObstacle) return;
            if (owner.GetComponent<IAirSteerableLaunchable>() is IAirSteerableLaunchable steerable)
                steerable.LaunchWithAirControl(upwardSpeed, maxMoveSpeed, acceleration);
            else
                LaunchFromObstacle(Vector3.ProjectOnPlane(Velocity, Vector3.up) + Vector3.up * upwardSpeed);
        }
=======
>>>>>>> main
        // A wind that carries the character over the ground (AirVent.DriftSpeed): false when it is not that
        // kind of character or cannot be carried right now, and the vent pushes its bodies instead.
        public bool Blow(Vector3 velocity) => CanReceiveObstacle && wind != null && wind.Blow(velocity);
        // Wind is continuous acceleration, not a repeated hit/stagger. Reject
        // puppets via their kinematic body, then push every body part equally.
        public Vector3 Accelerate(Vector3 acceleration, float limit, float dt)
        {
            if (!CanReceiveObstacle || limit <= 0 || acceleration.sqrMagnitude < .000001f) return Vector3.zero;
            Vector3 axis=acceleration.normalized;
            float amount=Mathf.Min(acceleration.magnitude * dt,Mathf.Max(0,limit-Vector3.Dot(Velocity,axis)));
            Vector3 change=axis*amount;
            foreach(var body in bodies) if(body != null && !body.isKinematic) body.AddForce(change,ForceMode.VelocityChange);
            return change;
        }
    }
}
