using ChessFight.Gameplay;
using UnityEngine;
using Solid = ChessFight.PawnRush.YardKit.Solid;

namespace ChessFight.PawnRush
{
    // The turning part of a SlewCrane (R662; R1175 without its load, which the crane now also hoists: CraneRaft): the
    // crane's house on its drum, the jib with its counterweight and the lantern at its end, turned about the drum's middle to
    // the crane's heading, a pure function of ObstacleClock. Pictures only, all of it over everyone's heads.
    public sealed class SlewJib : Obstacle
    {
        [SerializeField] SlewCrane crane;
        bool built;

        public void Configure(SlewCrane crane) => this.crane = crane;

        protected override void Awake()
        {
            if (crane == null) crane = GetComponentInParent<SlewCrane>();
            Build();
            base.Awake();
        }

        void Build()
        {
            if (built || crane == null) return;
            built = true;
            float r1 = crane.OuterRadius, jib = crane.JibHeight, top = crane.DrumHeight;
            YardKit.Box(transform, "Crane house", new Vector3(-.2f, top + .9f, 0f), new Vector3(2f, 1.8f, 1.8f), YardKit.WoodDark, Solid.None);
            YardKit.Box(transform, "House roof", new Vector3(-.2f, top + 1.9f, 0f), new Vector3(2.3f, .2f, 2.1f), YardKit.Roof, Solid.None);
            YardKit.Ring(transform, "Treadwheel", new Vector3(-.2f, top + 1.05f, 1.0f), Vector3.forward, .85f, .12f, .1f, 16, YardKit.WoodLight, Solid.None);
            YardKit.Box(transform, "Jib", new Vector3((r1 + .4f - 2.6f) * .5f, jib, 0f), new Vector3(r1 + .4f + 2.6f, .4f, .4f), YardKit.WoodDark, Solid.None);
            YardKit.Box(transform, "Counterweight", new Vector3(-2.4f, jib - .6f, 0f), new Vector3(1f, 1f, 1f), YardKit.Iron, Solid.None);
            // A brace from the house up to the jib, at 45 degrees.
            float run = Mathf.Min(r1 * .45f, jib - top - 2f);
            var a = new Vector3(.8f, top + 1.9f, 0f);
            var b = new Vector3(.8f + run, top + 1.9f + run, 0f);
            YardKit.Box(transform, "Jib brace", (a + b) * .5f, new Vector3(.22f, (b - a).magnitude, .22f), YardKit.WoodDark, Solid.None,
                        Quaternion.FromToRotation(Vector3.up, (b - a).normalized));
            // R685 (승규 "신호등도 그래픽 더 좋게"): a lantern hung under the jib's end, its glass the crane's colour.
            var lamp = YardLantern.GlassMaterial("M_YardSlewLamp", YardWarn.Go);
            YardLantern.Build(transform, "Jib lamp", new Vector3(r1 + .1f, jib - .65f, 0f), .4f, lamp);
            crane.SetLamp(lamp);
        }

        protected override void Evaluate(double time, out Vector3 position, out Quaternion rotation)
        {
            position = StartPosition;
            rotation = crane != null ? StartRotation * Quaternion.Euler(0f, crane.HeadingAt(time), 0f) : StartRotation;
        }
    }
}
