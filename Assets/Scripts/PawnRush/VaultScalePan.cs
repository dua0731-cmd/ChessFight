using ChessFight.Gameplay;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // One pan of the royal vault's great scales (R928, spec v6 §5, V22): a round deck on a kinematic body that VaultScales
    // lifts and lowers. It only carries: whoever stands on it reads its motion through IMovingSurface and rides along, as on
    // any obstacle. Where its transform is when it wakes is its level pose (the deck's top middle at the terrace's height);
    // the scales hand it its height from level every physics step.
    //
    // StateDrivenMover: moved by VaultScales, whose state is the weight standing on the pans, not the shared clock (see there:
    // the authority decides and the host sends the state in the course state).
    [RequireComponent(typeof(Rigidbody))]
    public sealed class VaultScalePan : MonoBehaviour, IMovingSurface
    {
        [Tooltip("-1 west, +1 east")]
        [SerializeField] int column;
        [Tooltip("-1 south, +1 north")]
        [SerializeField] int row;

        VaultScales scales;
        Rigidbody body;
        Vector3 level, up = Vector3.up;
        float offset, velocity;

        public int Column => column;
        public int Row => row;
        // The deck's top middle at level and now (world), and its height from level now (m, up positive) and its speed (m/s).
        public Vector3 Level => level;
        public Vector3 Top => level + up * offset;
        public float Offset => offset;
        public float Speed => velocity;

        // By VaultScales.Configure, on an inactive object.
        public void Configure(VaultScales scales, int column, int row)
        {
            this.scales = scales;
            this.column = column < 0 ? -1 : 1;
            this.row = row < 0 ? -1 : 1;
        }

        void Awake()
        {
            body = GetComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            level = transform.position;
            up = transform.up;
        }

        // From VaultScales, once a physics step: where this step takes the pan.
        internal void Set(float next, float dt)
        {
            velocity = dt > 0f ? (next - offset) / dt : 0f;
            offset = next;
        }

        // From VaultScales' FixedUpdate.
        internal void Move()
        {
            if (body != null) body.MovePosition(level + up * offset);
        }

        // The step about to run (IMovingSurface): the scales work it out for whoever asks first, a rider or themselves.
        public Vector3 PointVelocity(Vector3 worldPoint)
        {
            if (scales != null) scales.Step();
            return up * velocity;
        }

        public Quaternion DeltaRotation => Quaternion.identity;
    }
}
