using System;
using System.Collections.Generic;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.Gameplay
{
    // A rope, a chain or a pendulum swing (Queen of the Hill M6), hanging from this
    // object's position: the swing of S4, the chains of S2, S6 and S8, the clock
    // pendulum of S5. A character takes hold of it with the grab button and hangs
    // on, climbs it with W/S, and lets go (Space, or the button) with the speed of
    // the rope where its hands were.
    //
    // Like every Obstacle its pose is a pure function of the shared clock (G2): the
    // line swings about its local X axis, swingDegrees * sin(2 pi (t + phase) / period)
    // toward local forward, so every PC sees it in the same place without a packet.
    // 0 degrees is a still rope or chain to climb. The line itself has no collider:
    // it never pushes anyone; characters find it through All.
    //
    // R1059 (the grand banquet hall's easy way): from a moment on the shared clock (HoldEnds) it may stop a while at
    // each end of its swing and swing between them as before (BanquetEasyRules.HeldSwing) - still a pure function of
    // the clock. Configure leaves that as it is.
    public sealed class RopeLine : MonoBehaviour
    {
        [Tooltip("From the top (this object) to the bottom end, metres.")]
        [SerializeField] float length = 6f;
        [Tooltip("How far it swings each way, degrees. 0: it hangs still.")]
        [SerializeField] float swingDegrees;
        [Tooltip("Seconds for a whole swing, there and back.")]
        [SerializeField] float period = 5f;
        [Tooltip("Seconds added to the shared clock, so swings side by side are out of step.")]
        [SerializeField] float phase;
        [Tooltip("Drawn as a cylinder this thick along the line. 0: draw nothing (the scene has its own art).")]
        [SerializeField] float thickness = 0.08f;
        [SerializeField] Material material;

        static readonly List<RopeLine> active = new List<RopeLine>();
        Transform drawn;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => active.Clear();

        public static IReadOnlyList<RopeLine> All => active;

        public float Length => length;
        public float SwingDegrees => swingDegrees;
        public float Period => period;
        public Vector3 Top => transform.position;

        // For ropes built from code (test beds).
        public void Configure(float length, float swingDegrees = 0f, float period = 5f, float phase = 0f,
                              float thickness = 0.08f, Material material = null)
        {
            this.length = Mathf.Max(0.1f, length);
            this.swingDegrees = swingDegrees;
            this.period = period;
            this.phase = phase;
            this.thickness = thickness;
            this.material = material;
            if (drawn != null) Destroy(drawn.gameObject);
            drawn = null;
            Draw(ObstacleClock.Now);
        }

        bool Swings => Mathf.Abs(swingDegrees) > 1e-3f && period > 1e-3f;

        double Cycle(double time) => 2.0 * Math.PI * (time + phase) / period;

        // R1059: from `holdFrom` on, held `hold` seconds at each end, on a held cycle `heldPhase` seconds in.
        double holdFrom = double.PositiveInfinity;
        float hold, heldPhase;

        public bool Held => !double.IsPositiveInfinity(holdFrom);
        public double HeldFrom => holdFrom;
        public float Hold => hold;

        // From `from` on (a moment when this swing is at an end, and the held one holds there: BanquetEasyRules.HoldFrom)
        // it stops `holdSeconds` at each end; `heldPhaseSeconds` is the held cycle's phase (BanquetEasyRules.HeldPhase).
        public void HoldEnds(double from, float holdSeconds, float heldPhaseSeconds)
        {
            holdFrom = from;
            hold = Mathf.Max(0f, holdSeconds);
            heldPhase = heldPhaseSeconds;
        }

        // Back to the plain swing (a new round).
        public void Unhold() => holdFrom = double.PositiveInfinity;

        // -1 .. 1 of the swing at `time`, and how fast that changes a second.
        double Unit(double time, out double rate)
        {
            if (time >= holdFrom) return BanquetEasyRules.HeldSwing(time, period, heldPhase, out rate, hold);
            double a = Cycle(time);
            rate = 2.0 * Math.PI / period * Math.Cos(a);
            return Math.Sin(a);
        }

        // Radians off straight down at `time`, positive toward local forward.
        public float Angle(double time) => Swings ? swingDegrees * Mathf.Deg2Rad * (float)Unit(time, out _) : 0f;

        float AngleRate(double time)
        {
            if (!Swings) return 0f;
            Unit(time, out double rate);
            return swingDegrees * Mathf.Deg2Rad * (float)rate;
        }

        // Down the line, a unit vector.
        public Vector3 Direction(double time)
        {
            float a = Angle(time);
            return transform.rotation * new Vector3(0f, -Mathf.Cos(a), Mathf.Sin(a));
        }

        // The point `s` metres down the line.
        public Vector3 Point(float s, double time) => Top + Direction(time) * Mathf.Clamp(s, 0f, length);

        // How fast that point is moving.
        public Vector3 PointVelocity(float s, double time)
        {
            float a = Angle(time);
            return transform.rotation * new Vector3(0f, Mathf.Sin(a), Mathf.Cos(a)) * (Mathf.Clamp(s, 0f, length) * AngleRate(time));
        }

        // How far `point` is from the line, and how far down the line (0..length) its nearest point is.
        public float Distance(Vector3 point, double time, out float s)
        {
            Vector3 down = Direction(time);
            s = Mathf.Clamp(Vector3.Dot(point - Top, down), 0f, length);
            return Vector3.Distance(point, Top + down * s);
        }

        // Seconds until it is next at its far end (swung furthest toward local forward), or at the near end. Held, until
        // it next gets there (0 while it holds there).
        public float SecondsToEnd(bool far, double time)
        {
            if (!Swings) return 0f;
            if (time >= holdFrom)
            {
                double cycle = period + 2.0 * hold, at = far ? .5 * period : period + hold;
                double u = (time + heldPhase - at) % cycle;
                if (u < 0.0) u += cycle;
                return u < hold ? 0f : (float)(cycle - u);
            }
            double quarter = period * (far ? 0.25 : 0.75);
            double t = (time + phase - quarter) / period;
            return (float)((Math.Ceiling(t) - t) * period);
        }

        void OnEnable()
        {
            active.Add(this);
            Draw(ObstacleClock.Now);
        }

        void OnDisable() => active.Remove(this);

        void LateUpdate() => Draw(ObstacleClock.Now);

        void Draw(double time)
        {
            if (thickness <= 0f) return;
            if (drawn == null)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                go.name = "Line";
                var c = go.GetComponent<Collider>();
                if (c != null) DestroyImmediate(c);   // not even for a frame: it would push whoever it met
                if (material != null) go.GetComponent<MeshRenderer>().sharedMaterial = material;
                drawn = go.transform;
                drawn.SetParent(transform, false);
            }
            Vector3 down = Direction(time);
            // The primitive is 2 m tall along its own up: half the length, centred halfway down.
            drawn.SetPositionAndRotation(Top + down * (length * 0.5f), Quaternion.FromToRotation(Vector3.up, -down));
            Vector3 parent = transform.lossyScale;
            drawn.localScale = new Vector3(thickness / Mathf.Max(1e-4f, parent.x), length * 0.5f / Mathf.Max(1e-4f, parent.y),
                thickness / Mathf.Max(1e-4f, parent.z));
        }
    }
}
