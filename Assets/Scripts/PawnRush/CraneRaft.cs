using ChessFight.Gameplay;
using UnityEngine;
using Solid = ChessFight.PawnRush.YardKit.Solid;

namespace ChessFight.PawnRush
{
    // The log raft a SlewCrane lays over the log pond as a bridge (R1175): lying, a step up from either bank; hoisted with
    // whoever is on it, slewed to the other dock, lowered. Its pose is the crane's heading and lift, a pure function of
    // ObstacleClock. Riders are carried as on any obstacle (IMovingSurface). No railing: they shove each other off.
    //
    // Only its underside hits, and only coming down (as a HoistPallet's): whoever stands where it lands is shoved out to the
    // side they are on, along the bank and never towards the water, knocked down and let through it until clear; whoever it still comes
    // to rest on is lifted out on top of it, on board, never held inside.
    //
    // This object is the drum's middle on the floor; the raft lies along its local +x.
    public sealed class CraneRaft : Obstacle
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
            // Its underside 2 cm off the banks, so the two never fight for one place.
            float r0 = crane.InnerRadius, length = crane.OuterRadius - r0, width = crane.RaftWidth, top = crane.RaftTop, thick = top - .02f;
            var middle = new Vector3(r0 + length * .5f, top - thick * .5f, 0f);
            var deck = YardKit.Box(transform, "Raft deck", middle, new Vector3(length, thick, width), YardKit.WoodLight, Solid.NoClimb);
            deck.AddComponent<CourseFloor>();
            for (int i = 1; i < 6; i++)
                YardKit.Box(transform, "Raft seam", new Vector3(middle.x, top + .003f, width * (i / 6f - .5f)), new Vector3(length, .01f, .03f), YardKit.WoodDark, Solid.None);
            foreach (float r in new[] { r0 + .5f, r0 + length * .5f, r0 + length - .5f })
                YardKit.Box(transform, "Raft binding", new Vector3(r, top + .004f, 0f), new Vector3(.16f, .012f, width + .02f), YardKit.Iron, Solid.None);

            var line = new GameObject("Raft line").transform;
            line.SetParent(transform, false);
            line.localRotation = Quaternion.LookRotation(Vector3.right, Vector3.up);
            const float under = .43f;
            var impact = YardKit.Shell(transform, "Raft underside (hit)", new Vector3(middle.x, top - thick - under * .5f, 0f),
                                       new Vector3(length - .04f, under, width - .04f), crane.Push);
            impact.solid = deck.GetComponent<BoxCollider>();
            impact.judgePart = true;
            impact.onFloor = false;
            impact.fromCentre = true;   // coming down it does not slew: its middle's speed is every part's
            impact.lane = line;
            impact.alongShare = 0f;
            impact.speedScale = 0f;
            impact.maxPush = crane.Push;
            impact.lift = 1f;
            impact.minSpeed = .1f;
            impact.knockdownSpeed = 1.2f;
            impact.knockdownSeconds = 1f;
            impact.cooldown = .7f;
            impact.ghostSeconds = 3f;
            impact.liftOut = 3.2f;
            impact.replaceSpeed = true;
            impact.course = crane.Course;
            impact.forwardShare = .6f;
            impact.shoreFrame = crane.transform;
            impact.shore = crane.Shore;
        }

        protected override void Evaluate(double time, out Vector3 position, out Quaternion rotation)
        {
            position = StartPosition;
            rotation = StartRotation;
            if (crane == null) return;
            position += Vector3.up * crane.LiftAt(time);
            rotation = StartRotation * Quaternion.Euler(0f, crane.HeadingAt(time), 0f);
        }
    }
}
