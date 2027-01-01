using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // R1215, trial 3 of the last stair (ThroneTrialSection): the throne's dais, hinged on its front edge (this object's
    // origin; the dais lies along its +z). Once every Cycle seconds it shivers for Warn seconds with its edges red, tips
    // forward to the stair's own angle, stays there and comes down again: a pure function of the shared clock, so every PC
    // sees the same. On the machine that simulates the pawns whoever is on it as it tips is knocked over, once a tip, and
    // tumbles down the stair; the tilt alone would not do it (a pawn walks 33 degrees).
    public sealed class TiltingDais : Obstacle
    {
        public const float Cycle = 18f, Warn = 2f, Rise = .6f, Hold = 1.4f, Fall = 1f, Angle = 33f;
        const float ShakeDegrees = .5f, KnockFrom = .3f, KnockSeconds = 1f, PushOut = 3.5f, PushUp = 1f;

        [SerializeField] Vector3 reach;           // the space over the dais: half width, height, depth
        [SerializeField] Renderer[] level, warning;

        readonly HashSet<ICharacterDriver> thrown = new HashSet<ICharacterDriver>();
        static readonly Collider[] near = new Collider[512];
        int shown = -1;

        public void Configure(Vector3 space, Renderer[] whenLevel, Renderer[] whenWarning)
        {
            reach = space;
            level = whenLevel;
            warning = whenWarning;
        }

        // Seconds into the cycle: level first, then Warn, Rise, Hold, Fall.
        static float Into(double time)
        {
            double u = time % Cycle;
            return (float)(u < 0.0 ? u + Cycle : u);
        }

        const float WarnAt = Cycle - Fall - Hold - Rise - Warn, TipAt = WarnAt + Warn;

        // 0 level, 1 tipped all the way.
        public static float TipOf(double time)
        {
            float u = Into(time) - TipAt;
            if (u <= 0f) return 0f;
            if (u < Rise) return Mathf.SmoothStep(0f, 1f, u / Rise);
            u -= Rise + Hold;
            return u <= 0f ? 1f : 1f - Mathf.SmoothStep(0f, 1f, u / Fall);
        }

        public static bool Warns(double time)
        {
            float u = Into(time);
            return u >= WarnAt && u < TipAt;
        }

        protected override void Evaluate(double time, out Vector3 position, out Quaternion rotation)
        {
            position = StartPosition;
            float degrees = Angle * TipOf(time);
            if (Warns(time))
            {
                float u = Into(time) - WarnAt;
                degrees += ShakeDegrees * Mathf.Min(1f, u) * Mathf.Abs(Mathf.Sin(u * 22f));
            }
            rotation = StartRotation * Quaternion.Euler(-degrees, 0f, 0f);
        }

        protected override void FixedUpdate()
        {
            base.FixedUpdate();
            if (!ObstacleClock.Authority) return;
            double now = ObstacleClock.Now + phase;
            // From the tip's first third until it is level again; coming down it only carries.
            bool throws = TipOf(now) >= KnockFrom && Into(now) < TipAt + Rise + Hold;
            if (!throws)
            {
                if (thrown.Count > 0) thrown.Clear();
                return;
            }
            var half = new Vector3(reach.x, reach.y * .5f, reach.z * .5f);
            int n = Physics.OverlapBoxNonAlloc(transform.TransformPoint(new Vector3(0f, half.y, half.z)), half, near, transform.rotation, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var driver = near[i].GetComponentInParent<ICharacterDriver>();
                if (driver == null || !thrown.Add(driver)) continue;
                var hit = near[i].GetComponentInParent<IHitReceiver>();
                if (hit != null) hit.ApplyHit(StartRotation * new Vector3(0f, PushUp, -PushOut), KnockSeconds, 0f, true);
            }
        }

        void Update()
        {
            double now = ObstacleClock.Now + phase;
            int look = Warns(now) || TipOf(now) > 0f ? 1 : 0;
            if (look == shown) return;
            shown = look;
            if (level != null) foreach (var r in level) if (r != null) r.enabled = look == 0;
            if (warning != null) foreach (var r in warning) if (r != null) r.enabled = look == 1;
        }
    }
}
