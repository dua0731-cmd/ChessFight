using ChessFight.Gameplay;
using UnityEngine;

namespace ChessFight.ProtectKing
{
    // seoungtest: the Royal Library course (pr/2, GiantChessCourse scene) was written against pr/2's lighter
    // Obstacle base (identity + clock only) and its abstract ObstacleMotion. This branch's Obstacle drives a
    // kinematic Rigidbody from Evaluate and its ObstacleMotion is a sealed inspector-driven mover, so the
    // imported library pieces derive from these two copies of pr/2's bases instead. Nothing else uses them.
    public abstract class RoyalLibraryObstacle : MonoBehaviour
    {
        protected double SharedTime => ObstacleClock.Now;
    }

    // pr/2's ObstacleMotion: shared Rigidbody transport; the concrete class writes the pose.
    public abstract class RoyalLibraryMotion : RoyalLibraryObstacle
    {
        Rigidbody body;
        ImportedMovingSurface surface;
        protected Vector3 Origin { get; private set; }
        protected Quaternion RestRotation { get; private set; }
        public virtual float KnockbackForce => 0f;
        public virtual float UpwardForce => 0f;
        public virtual float HitCooldown => .35f;

        protected virtual Rigidbody MotionBody => GetComponent<Rigidbody>();

        protected virtual void Awake()
        {
            body = MotionBody;
            if (body == null) body = gameObject.AddComponent<Rigidbody>();
            body.isKinematic = true; body.useGravity = false;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            Origin = body.position; RestRotation = body.rotation;
            ImportedMovingSurface.Bind(body, Evaluate, () => isActiveAndEnabled);
            surface = body.GetComponent<ImportedMovingSurface>();
            var first = Evaluate(SharedTime); body.position = first.position; body.rotation = first.rotation;
        }

        protected abstract Pose Evaluate(double time);

        int clockJumps;

        protected void FixedUpdate()
        {
            var pose = Evaluate(SharedTime);
            if (ObstacleClock.Cut(ref clockJumps)) { body.position = pose.position; body.rotation = pose.rotation; return; }   // R1149: not swept there
            body.MovePosition(pose.position); body.MoveRotation(pose.rotation);
        }

        public Vector3 PointVelocity(Vector3 point) => surface != null ? surface.PointVelocity(point) : Vector3.zero;

        protected Vector3 TranslationAxis(Vector3 axis, bool local)
        {
            var unit = axis.sqrMagnitude > .001f ? axis.normalized : Vector3.right;
            return local ? RestRotation * unit : unit;
        }

        protected static float Wave(double time, float period, float phase) =>
            (float)System.Math.Sin((time / System.Math.Max(.5f, period) + phase) % 1 * System.Math.PI * 2);
    }
}
