using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // The round's seed for the Royal Chapel's clock devices (R1131): PawnRushSection hands it over when the section is
    // configured (ISectionPart), and the font, the votive candles, the organ and the rose window read it from here. It sits on Content, whose
    // frame is the section's (RoyalChapelRules' x, y, z).
    public sealed class ChapelRound : MonoBehaviour, ISectionPart
    {
        [SerializeField] int seed = 1;

        public int Seed => seed;

        public void OnSection(PawnRushSection section) => seed = section.Seed;
    }

    // A piece of the chapel moved by the shared clock and the round's seed (R1131 v4): a dish, an organ's key, a censer.
    public abstract class ChapelMover : Obstacle
    {
        [SerializeField] protected ChapelRound round;

        int lastSeed, placed;
        double placedAt = double.NaN;

        protected int Seed => round != null ? round.Seed : 1;

        protected override bool JumpsBetween(double from, double to)
        {
            // The first two steps too. Its place is the round's (the seed's), far from where the prefab was saved, and until
            // the first step is simulated the body still stands there: what Awake and that step set is put back (the body's
            // interpolation). The second step swept a dish 17 m across the font and batted a pawn off the entry balcony at
            // 64 m/s (bot test, 12-23).
            if (to != placedAt) { placedAt = to; placed++; }
            bool cut = placed <= 2 || Seed != lastSeed;
            lastSeed = Seed;
            return cut;
        }
    }

    // The wax running down the chute (R1131): the chute's slab does not move but says it does (IMovingSurface), so a pawn
    // standing on it is carried down at `speed` along this object's local z (the slope's way down, CourseBuilder.SlopeBetween)
    // over and above its own steps - and cannot walk back up. Only over the slab's top, within EdgeMargin of its sides
    // (ConveyorBeltSurface's R685 rule: a hand on the side or a ray catching the edge is not carried), and not down in a socket.
    // This object is the slope's frame: x across it, z down along it from its mouth, its top at y 0; metres (v5: the slab is
    // one pierced sheet, ChapelMesh.Pierced, no longer a scaled box).
    public sealed class ChapelWaxFlow : MonoBehaviour, IMovingSurface
    {
        [SerializeField] float speed = 3f, half = 5f, run = 24f;

        public float Speed => speed;

        public void Configure(float flow, float halfWide, float along)
        {
            speed = flow;
            half = halfWide;
            run = along;
        }

        const float EdgeMargin = .06f, TopBand = .12f;

        public Vector3 PointVelocity(Vector3 worldPoint)
        {
            var p = transform.InverseTransformPoint(worldPoint);
            bool onTop = Mathf.Abs(p.x) <= half - EdgeMargin && p.y >= -TopBand && p.z >= 0f && p.z <= run;
            return onTop ? transform.forward * speed : Vector3.zero;
        }

        public Quaternion DeltaRotation => Quaternion.identity;
    }

    // Who is where for the chapel's devices, on the PC that simulates the characters (offline, or the host): the
    // characters with a collider in a box, and what each lets a device do to it (looked up next to its driver).
    static class ChapelReach
    {
        static readonly Collider[] near = new Collider[256];

        // The characters in the box (world centre, half size, turn), into `into` (cleared first).
        public static List<ICharacterDriver> In(Vector3 centre, Vector3 half, Quaternion turn, List<ICharacterDriver> into)
        {
            into.Clear();
            int n = Physics.OverlapBoxNonAlloc(centre, half, near, turn, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var one = near[i].GetComponentInParent<ICharacterDriver>();
                if (one == null || one is Object o && o == null || one.FollowTarget == null || into.Contains(one)) continue;
                into.Add(one);
            }
            return into;
        }

        // The characters whose bodies come within `radius` of a point, into `into` (cleared first): the font's, with a dozen
        // ragdolls among its dishes and its rim in reach at once, so its own large buffer, and nothing without a body asked.
        static readonly Collider[] wide = new Collider[1024];

        public static List<ICharacterDriver> Near(Vector3 centre, float radius, List<ICharacterDriver> into)
        {
            into.Clear();
            int n = Physics.OverlapSphereNonAlloc(centre, radius, wide, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                if (wide[i].attachedRigidbody == null) continue;
                var one = wide[i].GetComponentInParent<ICharacterDriver>();
                if (one == null || one is Object o && o == null || one.FollowTarget == null || into.Contains(one)) continue;
                into.Add(one);
            }
            return into;
        }

        // A character some part of whose body comes close to an upright round thing: that part's nearest point.
        public struct Touch
        {
            public ICharacterDriver Who;
            public Vector3 At;
            public float Off;
        }

        // The characters any part of whose body comes within `radius` of the line from `foot` up to `tall` along `up`, each with its
        // nearest point to it, into `into` (cleared first). `turn` is a frame whose y is `up`.
        public static List<Touch> Round(Vector3 foot, Vector3 up, float tall, float radius, Quaternion turn, List<Touch> into)
        {
            into.Clear();
            int n = Physics.OverlapBoxNonAlloc(foot + up * (tall * .5f), new Vector3(radius, tall * .5f, radius), near, turn, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var part = near[i];
                if (part.attachedRigidbody == null) continue;
                var one = part.GetComponentInParent<ICharacterDriver>();
                if (one == null || one is Object o && o == null || one.FollowTarget == null) continue;
                var axis = foot + up * Mathf.Clamp(Vector3.Dot(part.bounds.center - foot, up), 0f, tall);
                var at = part.ClosestPoint(axis);
                var off = at - axis;
                off -= up * Vector3.Dot(off, up);
                float far = off.magnitude;
                if (far > radius) continue;
                int seen = into.FindIndex(t => ReferenceEquals(t.Who, one));
                if (seen < 0) into.Add(new Touch { Who = one, At = at, Off = far });
                else if (far < into[seen].Off) into[seen] = new Touch { Who = one, At = at, Off = far };
            }
            return into;
        }

        public static Vector3 Hips(ICharacterDriver driver) => driver.FollowTarget.position;

        public static T Part<T>(ICharacterDriver driver) where T : class => driver as T ?? (driver as Component)?.GetComponentInParent<T>();

        public static bool Down(ICharacterDriver driver) => Part<IMiniGamePawn>(driver)?.Down ?? false;

        public static bool Diving(ICharacterDriver driver) => Part<IMiniGamePawn>(driver)?.Diving ?? false;

        // A hit: `push` m/s, down `knockdown` seconds (0: a stagger), letting go of whatever it holds.
        public static void Hit(ICharacterDriver driver, Component source, Vector3 push, float knockdown)
        {
            var hits = Part<IHitReceiver>(driver);
            if (hits == null) return;
            hits.ApplyHit(push, knockdown, 0f, true);
            YardKit.ReportHit(driver, source, push, knockdown);
        }

        // Thrown: its whole body at `velocity`, letting go, no knockdown (a carried one is set down first).
        public static void Launch(ICharacterDriver driver, Vector3 velocity)
        {
            Part<ICarriable>(driver)?.EndCarry(velocity);
            Part<ILaunchable>(driver)?.Launch(velocity);
        }

        // Whether a hand of the character holds a collider under `device`.
        public static bool Holds(ICharacterDriver driver, Transform device)
        {
            var mini = Part<IMiniGamePawn>(driver);
            if (mini == null) return false;
            for (int hand = 0; hand < 2; hand++)
            {
                var held = mini.Held(hand);
                if (held != null && held.transform.IsChildOf(device)) return true;
            }
            return false;
        }
    }
}
