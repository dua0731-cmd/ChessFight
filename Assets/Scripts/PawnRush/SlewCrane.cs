using System;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;
using Solid = ChessFight.PawnRush.YardKit.Solid;

namespace ChessFight.PawnRush
{
    // A treadwheel jib crane at the sorting yard's log pond (R1175, the user 12-24: "목재 크레인은 사실상 의미가 없는 장애물과
    // 마찬가지야. 크레인이란 요소 자체는 좋은데, 좀 더 의미있는 장애물로 기획하고 만들어줘"). Until then (R662) it swept a low beam over
    // an open floor, and whoever hopped it or walked behind it never needed the crane. Now it carries the way on: timber is
    // floated in a pond across the yard, and the crane lays a raft of logs over the water as a bridge, lifts it after a
    // moment, slews it over everyone's heads to its other dock and lays it there, and so on, back and forth.
    //
    // So its work is read, not dodged: run over while it lies, or step on late and ride it to the other dock, high over the
    // water, no railing, whoever else is on it shoving. Who misses it walks to where it comes down next - its shadow is on
    // the ground there from the moment it lifts - or to the other crane's, a quarter of a round behind. Coming down it knocks
    // whoever stands in that shadow aside (CraneRaft). Off the raft is the water: back to the last checkpoint.
    //
    // Told three ways: the lantern at the jib's end is green while the raft lies with BoardWarn seconds and more left, amber
    // in the last of them, red in the air; a bell strikes three times in the last second before the lift; the shadow
    // deepens until the raft is down. The motion is SortingYardRules.RaftCrane, a pure function of ObstacleClock - the same
    // on every PC without a packet, checked by the Core tests.
    //
    // This object is the drum's middle on the floor. Headings are degrees of Unity yaw in this object's frame: 0 points the
    // jib along local +x, -90 along local +z. Built from code on an inactive object: Configure, then switch it on.
    public sealed partial class SlewCrane : MonoBehaviour
    {
        [Header("Crane")]
        [SerializeField] float drumRadius = (float)SortingYardRules.CraneDrum;
        [Tooltip("Height of the drum (m): out of any jump's reach")]
        [SerializeField] float drumHeight = 2.4f;
        [Tooltip("Height of the jib (m): over whoever rides the raft and every beam near it")]
        [SerializeField] float jibHeight = 7.6f;
        [Header("Raft")]
        [Tooltip("The raft reaches from here to here (m from the drum's middle)")]
        [SerializeField] float innerRadius = (float)SortingYardRules.CraneInner;
        [SerializeField] float outerRadius = (float)SortingYardRules.CraneOuter;
        [SerializeField] float raftWidth = (float)SortingYardRules.CraneHalfWidth * 2f;
        [Tooltip("Height of the lying raft's top over the floor (m): a step, never a jump")]
        [SerializeField] float raftTop = (float)SortingYardRules.RaftTop;
        [Tooltip("The water's edges and its surface in this object's frame (z, z, y): where the shadow lies on it")]
        [SerializeField] Vector3 water = new Vector3(2.6f, 8.3f, -.5f);
        [Header("Work (Unity yaw degrees in this object's frame: 0 = local +x, -90 = local +z)")]
        [SerializeField] float headingA = -118f;
        [SerializeField] float headingB = -62f;
        [Tooltip("Seconds the raft lies as a bridge, is hoisted (and lowered), is slewed, and eases into and out of the slew")]
        [SerializeField] float dockSeconds = 2.4f;
        [SerializeField] float raiseSeconds = .7f;
        [SerializeField] float swingSeconds = 2.4f;
        [SerializeField] float rampSeconds = 1f;
        [Tooltip("How high it is hoisted (m): its underside over a jumping pawn's head")]
        [SerializeField] float liftHeight = 2.2f;
        [SerializeField] float phase;
        [Header("Coming down on someone")]
        [Tooltip("Push (m/s) aside from under it")]
        [SerializeField] float push = 4.5f;

        const float BoardWarn = .8f;
        static readonly float[] Strikes = { 1f, .65f, .3f };

        Transform course;
        SlewJib jib;
        CraneRaft raft;
        Material lampMaterial, shadowMaterial;
        Transform[] shadow = new Transform[0], ropes = new Transform[0];
        AudioSource bell;
        double struckLift = double.NaN;
        int struck;
        bool built;
        // The easy way: from settleAt on the raft lies at dock A for good.
        double settleAt = double.PositiveInfinity;

        // R685 (실사 예고): a coloured-glass lantern with a flame's flicker, the shadow of what comes down.
        static readonly Color Green = YardWarn.Go, Amber = YardWarn.Wait, Red = YardWarn.Stop;

        public float InnerRadius => innerRadius;
        public float OuterRadius => outerRadius;
        public float RaftWidth => raftWidth;
        public float RaftTop => raftTop;
        public float DrumRadius => drumRadius;
        public float DrumHeight => drumHeight;
        public float JibHeight => jibHeight;
        public float Push => push;
        public Transform Course => course;
        // The water's two edges in this object's frame (z, z).
        public Vector2 Shore => new Vector2(water.x, water.y);
        public SlewJib Jib => jib;
        public CraneRaft Raft => raft;

        SortingYardRules.RaftCrane Work => new SortingYardRules.RaftCrane
        {
            HeadingA = headingA, HeadingB = headingB, Dock = dockSeconds, Raise = raiseSeconds, Swing = swingSeconds, Ramp = rampSeconds,
            Height = liftHeight, Phase = phase,
        };

        public void Configure(SortingYardRules.RaftCrane work, float push, Vector3 water, Transform course)
        {
            headingA = (float)work.HeadingA;
            headingB = (float)work.HeadingB;
            dockSeconds = Mathf.Max(1.2f, (float)work.Dock);
            raiseSeconds = Mathf.Max(.3f, (float)work.Raise);
            swingSeconds = Mathf.Max(.5f, (float)work.Swing);
            rampSeconds = Mathf.Clamp((float)work.Ramp, 0f, swingSeconds * .5f);
            liftHeight = (float)work.Height;
            phase = (float)work.Phase;
            this.push = push;
            this.water = water;
            this.course = course;
            Build();
        }

        // ------------------------------------------------------------------ the work, from the clock

        public float HeadingAt(double time) => time >= settleAt ? headingA : (float)SortingYardRules.RaftHeading(Work, time);
        public float LiftAt(double time) => time >= settleAt ? 0f : (float)SortingYardRules.RaftLift(Work, time);
        // Seconds the raft still lies as a bridge from `time` (0: in the air), and until it next lies (0: it does).
        public float DockedFor(double time) => time >= settleAt ? 999f : (float)SortingYardRules.DockedFor(Work, time);
        public float DocksIn(double time) => time >= settleAt ? 0f : (float)SortingYardRules.DocksIn(Work, time);

        // The heading of the dock the raft lies at, or is on its way to.
        public float DockHeading(double time) => time < settleAt && SortingYardRules.AtB(Work, time) ? headingB : headingA;

        // The easy way (YardRelief): from the next time it lies at dock A the raft stays there. Once.
        public void Settle(double clock)
        {
            if (double.IsPositiveInfinity(settleAt)) settleAt = SortingYardRules.SettlesAt(Work, clock);
        }

        public bool Settled => !double.IsPositiveInfinity(settleAt);

        // A heading's direction in this object's frame.
        public static Vector3 Along(float heading)
        {
            float a = heading * Mathf.Deg2Rad;
            return new Vector3(Mathf.Cos(a), 0f, -Mathf.Sin(a));
        }

        // A place on the raft's middle line, `r` m from the mast, when it lies at that heading (world, on its top).
        public Vector3 On(float heading, float r) => transform.TransformPoint(Along(heading) * r + Vector3.up * raftTop);

        // ------------------------------------------------------------------ building

        void Build()
        {
            if (built) return;
            built = true;
            // The stone drum the crane stands on (never climbed), its band, the mast up to the jib.
            YardKit.Cylinder(transform, "Crane drum", new Vector3(0f, drumHeight * .5f, 0f), Vector3.up, drumRadius * 2f, drumHeight, YardKit.WallStone, Solid.NoClimb);
            YardKit.Cylinder(transform, "Drum band", new Vector3(0f, drumHeight - .15f, 0f), Vector3.up, drumRadius * 2f + .06f, .14f, YardKit.Iron, Solid.None);
            YardKit.Box(transform, "Crane mast", new Vector3(0f, (drumHeight + jibHeight) * .5f, 0f), new Vector3(.45f, jibHeight - drumHeight, .45f), YardKit.WoodDark, Solid.None);

            var turning = new GameObject("Slewing jib");
            turning.transform.SetParent(transform, false);
            jib = turning.AddComponent<SlewJib>();
            jib.Configure(this);
            var logs = new GameObject("Log raft");
            logs.transform.SetParent(transform, false);
            raft = logs.AddComponent<CraneRaft>();
            raft.Configure(this);

            // Two pairs of ropes from the jib to the raft's edges, drawn each frame between where the two are drawn.
            ropes = new Transform[4];
            for (int i = 0; i < ropes.Length; i++)
                ropes[i] = YardKit.Box(transform, "Raft rope", Vector3.zero, new Vector3(.06f, 1f, .06f), YardKit.WoodDark, Solid.None).transform;

            // The raft's shadow where it comes down: on either bank and on the water between them.
            shadowMaterial = new Material(Arena.Glow(YardWarn.With(YardWarn.Stop, .3f))) { name = "M_YardRaftShadow" };
            shadow = new Transform[3];
            for (int i = 0; i < shadow.Length; i++)
            {
                var part = YardKit.Box(transform, "Raft shadow", Vector3.zero, Vector3.one, shadowMaterial, Solid.None);
                var r = part.GetComponent<Renderer>();
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                r.enabled = false;
                shadow[i] = part.transform;
            }

            // The bell on the crane's house.
            bell = gameObject.AddComponent<AudioSource>();
            bell.clip = BellSound;
            bell.playOnAwake = false;
            bell.spatialBlend = 1f;
            bell.rolloffMode = AudioRolloffMode.Linear;
            bell.minDistance = 4f;
            bell.maxDistance = 30f;
            bell.dopplerLevel = 0f;
            SectionSoundGate.Gate(bell);
        }

        // The lamp at the jib's end (built by the jib, handed back here so the colour is set in one place).
        public void SetLamp(Material material) => lampMaterial = material;

        void LateUpdate()
        {
            if (!built) return;
            double now = ObstacleClock.Now;
            float docked = DockedFor(now), comes = DocksIn(now);
            if (lampMaterial != null)
            {
                var c = docked > BoardWarn ? Green : docked > 0f ? Amber : Red;
                float flame = YardWarn.Flicker(now, transform.position.x * .37f + transform.position.z * .11f);
                lampMaterial.color = new Color(c.r * flame, c.g * flame, c.b * flame, .92f);
            }
            Shadow(docked <= 0f, DockHeading(now), comes);
            Ropes();

            // Three bell strikes in the last second before a lift, once each per lift.
            if (docked > 0f && docked < 99f)
            {
                double lift = Math.Round(now + docked, 2);
                if (lift != struckLift)
                {
                    struckLift = lift;
                    struck = 0;
                }
                while (struck < Strikes.Length && docked <= Strikes[struck])
                {
                    bool late = docked < Strikes[struck] - .2f;   // skipped a frame by more than a strike's slack: stay quiet
                    struck++;
                    if (!late) bell.PlayOneShot(bell.clip, 1f);
                    if (!late) SoundTap.Say(bell.clip, bell.transform.position, 1f);
                }
            }
            SlewSound(HeadingAt(now));   // 2026-11-17: the post and ropes groaning as it slews (SlewCrane.Sound.cs)
        }

        // Faint from the moment the raft lifts, deepening until it is down.
        void Shadow(bool show, float heading, float comes)
        {
            foreach (var part in shadow)
            {
                var r = part.GetComponent<Renderer>();
                if (r.enabled != show) r.enabled = show;
            }
            if (!show) return;
            var d = Along(heading);
            float r0 = water.x / Mathf.Max(.1f, d.z), r1 = water.y / Mathf.Max(.1f, d.z);
            var turn = Quaternion.Euler(0f, heading, 0f);
            Lay(shadow[0], innerRadius, r0, .03f);
            Lay(shadow[1], r0, r1, water.z + .09f);
            Lay(shadow[2], r1, outerRadius, .03f);
            float air = raiseSeconds * 2f + swingSeconds;
            var c = YardWarn.Stop;
            c.a = .12f + .36f * YardWarn.Deepen(Mathf.Clamp01(1f - comes / air));
            shadowMaterial.color = c;

            void Lay(Transform part, float from, float to, float y)
            {
                part.localPosition = d * ((from + to) * .5f) + Vector3.up * y;
                part.localRotation = turn;
                part.localScale = new Vector3(Mathf.Max(.01f, to - from), .01f, raftWidth);
            }
        }

        void Ropes()
        {
            for (int i = 0; i < ropes.Length; i++)
            {
                float r = innerRadius + (outerRadius - innerRadius) * (i < 2 ? .2f : .76f), side = i % 2 == 0 ? -1f : 1f;
                var a = transform.InverseTransformPoint(jib.transform.TransformPoint(new Vector3(r, jibHeight - .3f, 0f)));
                var b = transform.InverseTransformPoint(raft.transform.TransformPoint(new Vector3(r, raftTop, side * (raftWidth * .5f - .06f))));
                var along = b - a;
                ropes[i].localPosition = (a + b) * .5f;
                ropes[i].localRotation = Quaternion.FromToRotation(Vector3.up, along.normalized);
                ropes[i].localScale = new Vector3(.06f, along.magnitude, .06f);
            }
        }

        void OnDestroy()
        {
            foreach (var m in new[] { lampMaterial, shadowMaterial })
                if (m != null) Destroy(m);
        }

        static AudioClip bellClip;

        // A yard bell: a bright strike with a few inharmonic partials ringing out, under a second. Made in code.
        static AudioClip BellSound
        {
            get
            {
                if (bellClip != null) return bellClip;
                const int rate = 22050, length = rate * 4 / 5;
                var data = new float[length];
                float peak = 1e-4f;
                float[] partials = { 1f, 2.1f, 2.76f, 4.07f }, weights = { 1f, .55f, .35f, .2f };
                for (int i = 0; i < length; i++)
                {
                    float t = (float)i / rate, v = 0f;
                    for (int k = 0; k < partials.Length; k++)
                        v += weights[k] * Mathf.Sin(2f * Mathf.PI * 880f * partials[k] * t) * Mathf.Exp(-t / (.32f / (1f + k * .6f)));
                    v *= Mathf.Min(1f, t / .002f);
                    data[i] = v;
                    peak = Mathf.Max(peak, Mathf.Abs(v));
                }
                for (int i = 0; i < length; i++) data[i] *= .7f / peak;
                bellClip = AudioClip.Create("YardCraneBell", length, 1, rate, false);
                bellClip.SetData(data, 0);
                return bellClip;
            }
        }

        void OnDrawGizmos()
        {
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.color = new Color(1f, .55f, .2f, .6f);
            foreach (float heading in new[] { headingA, headingB })
                Gizmos.DrawLine(Along(heading) * innerRadius, Along(heading) * outerRadius);
        }
    }
}
