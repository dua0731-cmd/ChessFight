using System.Collections.Generic;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // The royal wardrobe's pearl necklace ways (R1055; the user, 12-10: the pearls fixed, a landing shakes the pearl and the
    // ones before and behind it, and whoever stands on a shaking pearl stumbles). Every pearl is a kinematic body this part
    // moves: at rest where the builder put it, and while a shake runs through it, dipped and rolled about its string as
    // RoyalWardrobeRules.ShakePose says from the live shakes (RoyalWardrobeRules.Pearls.cs).
    //
    // StateDrivenMover: a shake starts because someone lands, not on the shared clock. The authority (offline, or the host:
    // ObstacleClock.Authority, the PC that simulates the characters, YardKit.Movable) watches both ways: a pawn whose hips fell
    // faster than ShakeLandSpeed within ShakeLandWithin and now stand on a pearl (RoyalWardrobeRules.OnPearl) has landed there
    // - a shake, at most one a pawn every ShakeCooldown. Whoever stands on a pearl a live shake reaches strongly enough in its
    // first half swing (ShakeStumbles) stumbles once for that shake: IStatusReceiver.Stagger and a nudge toward the side the
    // pearl leans to (IHitReceiver.ApplyHit with no knockdown) - never the pawn whose landing it was. Online the host sends the
    // live shakes (ISectionNetPart, ShakeNetBytes: where, and the clock tick of the landing); every PC poses the pearls from
    // them and the shared clock alike.
    public sealed class WardrobePearls : MonoBehaviour, ISectionPart, ISectionNetPart
    {
        [Tooltip("Every pearl, PearlIndex order: the west way's inner string, its outer string, then the east way's")]
        [SerializeField] Rigidbody[] pearls = new Rigidbody[0];

        readonly int[] codes = new int[RoyalWardrobeRules.ShakeEvents];
        readonly double[] times = new double[RoyalWardrobeRules.ShakeEvents];
        readonly ICharacterDriver[] landers = new ICharacterDriver[RoyalWardrobeRules.ShakeEvents];
        readonly HashSet<ICharacterDriver>[] stumbled = new HashSet<ICharacterDriver>[RoyalWardrobeRules.ShakeEvents];
        Vector3[] home;                     // each pearl's middle, in its parent's frame
        Quaternion[] homeTurn;
        bool[] away;                        // posed off its rest last step
        readonly Dictionary<ICharacterDriver, float> fellAt = new Dictionary<ICharacterDriver, float>();
        readonly Dictionary<ICharacterDriver, float> landedAt = new Dictionary<ICharacterDriver, float>();
        readonly HashSet<ICharacterDriver> seen = new HashSet<ICharacterDriver>();
        static readonly Collider[] found = new Collider[512];

        // Shakes set off and pawns stumbled since the round began (on this PC): the checks and the bots read them.
        public int Shakes { get; private set; }
        public int Stumbles { get; private set; }
        public int Count => pearls.Length;

        public static int PearlIndex(int way, int strand, int pearl) => (way * 2 + strand) * RoyalWardrobeRules.PearlsPerStrand + pearl;

        // For the builder: on an inactive object, before Awake.
        public void Configure(Rigidbody[] bodies) => pearls = bodies;

        void Awake()
        {
            for (int e = 0; e < codes.Length; e++)
            {
                codes[e] = RoyalWardrobeRules.ShakeNone;
                stumbled[e] = new HashSet<ICharacterDriver>();
            }
            home = new Vector3[pearls.Length];
            homeTurn = new Quaternion[pearls.Length];
            away = new bool[pearls.Length];
            for (int i = 0; i < pearls.Length; i++)
            {
                if (pearls[i] == null) continue;
                home[i] = pearls[i].transform.localPosition;
                homeTurn[i] = pearls[i].transform.localRotation;
            }
        }

        public void OnSection(PawnRushSection section)
        {
            for (int e = 0; e < codes.Length; e++)
            {
                codes[e] = RoyalWardrobeRules.ShakeNone;
                landers[e] = null;
                stumbled[e]?.Clear();
            }
            fellAt.Clear();
            landedAt.Clear();
            Shakes = Stumbles = 0;
            Pose(ObstacleClock.Now, true);
        }

        // A shake set off on a pearl now, as if someone had landed there (the checks; the authority's own landings).
        public void Shake(int way, int strand, int pearl) => Shake(way, strand, pearl, ObstacleClock.Now, null);

        // The live shakes, for the checks: the slot's code (ShakeNone: none) and the clock time of its landing.
        public int Code(int slot) => codes[slot];
        public double When(int slot) => times[slot];

        void Shake(int way, int strand, int pearl, double now, ICharacterDriver lander)
        {
            // An empty or spent slot, or else the oldest.
            int slot = 0;
            double oldest = double.MaxValue;
            for (int e = 0; e < codes.Length; e++)
            {
                if (!Live(e, now))
                {
                    slot = e;
                    break;
                }
                if (times[e] < oldest)
                {
                    oldest = times[e];
                    slot = e;
                }
            }
            codes[slot] = RoyalWardrobeRules.ShakeCode(way, strand, pearl);
            times[slot] = now;
            landers[slot] = lander;
            stumbled[slot].Clear();
            Shakes++;
        }

        bool Live(int e, double now) => codes[e] != RoyalWardrobeRules.ShakeNone && now - times[e] <= RoyalWardrobeRules.ShakeLife;

        void FixedUpdate()
        {
            double now = ObstacleClock.Now;
            if (ObstacleClock.Authority)
                for (int way = 0; way < 2; way++) Watch(way, now);
            Pose(now, false);
        }

        // Every pearl where the live shakes put it now; one at rest that was at rest is left alone.
        void Pose(double now, bool atOnce)
        {
            if (home == null) return;
            for (int i = 0; i < pearls.Length; i++)
            {
                var body = pearls[i];
                if (body == null) continue;
                var parent = body.transform.parent;
                int strands = RoyalWardrobeRules.PearlsPerStrand, way = i / (2 * strands), strand = i / strands % 2, pearl = i % strands;
                RoyalWardrobeRules.ShakePose(way, strand, pearl, codes, times, now, out double dip, out double lean);
                bool moved = System.Math.Abs(dip) > 1e-4 || System.Math.Abs(lean) > .01;
                if (!moved && !away[i] && !atOnce) continue;
                away[i] = moved;
                Vector3 local = home[i] + Vector3.up * (float)dip;
                // A positive lean tips the top outward, away from the middle line: on the east way toward +x, which a
                // turn about +z gives with a negative angle.
                Quaternion turn = homeTurn[i] * Quaternion.AngleAxis(-RoyalWardrobeRules.WaySide(way) * (float)lean, Vector3.forward);
                Vector3 world = parent != null ? parent.TransformPoint(local) : local;
                Quaternion worldTurn = parent != null ? parent.rotation * turn : turn;
                if (atOnce)
                {
                    body.transform.SetPositionAndRotation(world, worldTurn);
                    continue;
                }
                body.MovePosition(world);
                body.MoveRotation(worldTurn);
            }
        }

        // The authority's look at one way: who has landed on a pearl, and who stumbles.
        void Watch(int way, double now)
        {
            var frame = transform.parent;
            if (frame == null) return;
            float t = Time.time;
            double z0 = RoyalWardrobeRules.NeckZ0, z1 = RoyalWardrobeRules.NeckZ1;
            Vector3 centre = frame.TransformPoint(new Vector3((float)(RoyalWardrobeRules.WaySide(way) * RoyalWardrobeRules.WayMiddle),
                                                             (float)RoyalWardrobeRules.WayY + 1f, (float)((z0 + z1) / 2)));
            Vector3 half = new Vector3((float)(RoyalWardrobeRules.StrandGap / 2 + RoyalWardrobeRules.PearlDiameter / 2) + .5f, 1.6f, (float)((z1 - z0) / 2));
            int n = Physics.OverlapBoxNonAlloc(centre, half, found, frame.rotation, ~0, QueryTriggerInteraction.Ignore);
            seen.Clear();
            for (int i = 0; i < n; i++)
            {
                if (!YardKit.Movable(found[i], out var driver, out var hits) || !seen.Add(driver)) continue;
                if (!(driver is Component who)) continue;
                var pawn = driver as IMiniGamePawn ?? who.GetComponentInParent<IMiniGamePawn>();
                if (pawn != null && pawn.Down) continue;
                var hips = driver.FollowTarget;
                if (hips == null) continue;
                var body = hips.GetComponent<Rigidbody>();
                float rise = pawn != null ? pawn.HipsVelocity.y : body != null ? body.linearVelocity.y : 0f;
                if (rise < -(float)RoyalWardrobeRules.ShakeLandSpeed) fellAt[driver] = t;
                Vector3 local = frame.InverseTransformPoint(hips.position);
                if (!RoyalWardrobeRules.OnPearl(way, local.x, local.y, local.z, rise, out int strand, out int pearl)) continue;
                // Come down here just now: a shake.
                if (fellAt.TryGetValue(driver, out float fell) && t - fell <= RoyalWardrobeRules.ShakeLandWithin
                    && (!landedAt.TryGetValue(driver, out float last) || t - last >= RoyalWardrobeRules.ShakeCooldown))
                {
                    Shake(way, strand, pearl, now, driver);
                    landedAt[driver] = t;
                    fellAt.Remove(driver);
                }
                Stumble(way, strand, pearl, now, driver, who, hits);
            }
            if (fellAt.Count + landedAt.Count > 64) Forget(t);
        }

        // A pawn standing on (way, strand, pearl): each live shake of that way that reaches it hard enough in its first half
        // swing staggers it once, and nudges it the way the pearl leans.
        void Stumble(int way, int strand, int pearl, double now, ICharacterDriver driver, Component who, IHitReceiver hits)
        {
            for (int e = 0; e < codes.Length; e++)
            {
                int code = codes[e];
                if (!Live(e, now) || RoyalWardrobeRules.ShakeWay(code) != way || ReferenceEquals(landers[e], driver) || stumbled[e].Contains(driver)) continue;
                int strand0 = RoyalWardrobeRules.ShakeStrand(code), pearl0 = RoyalWardrobeRules.ShakePearl(code);
                if (!RoyalWardrobeRules.ShakeStumbles(strand0, pearl0, now - times[e], strand, pearl)) continue;
                stumbled[e].Add(driver);
                var status = driver as IStatusReceiver ?? who.GetComponentInParent<IStatusReceiver>();
                if (status == null || !status.Stagger((float)RoyalWardrobeRules.StumbleSeconds)) continue;
                float outward = RoyalWardrobeRules.WaySide(way) * RoyalWardrobeRules.StumbleOutward(pearl0, pearl);
                Vector3 nudge = transform.parent.TransformDirection(Vector3.right * outward * (float)RoyalWardrobeRules.StumbleNudge);
                hits?.ApplyHit(nudge, 0f, 0f, false);
                YardKit.ReportHit(driver, this, nudge, 0f);
                Stumbles++;
                return;
            }
        }

        // Whoever fell or landed long ago, or is gone.
        void Forget(float now)
        {
            foreach (var map in new[] { fellAt, landedAt })
            {
                var old = new List<ICharacterDriver>();
                foreach (var pair in map)
                    if (now - pair.Value > 10f || (pair.Key is Object o && o == null)) old.Add(pair.Key);
                foreach (var key in old) map.Remove(key);
            }
        }

        // ------------------------------------------------------------------ online

        public int NetBytes => RoyalWardrobeRules.ShakeNetBytes;

        public void WriteNet(ref NetBlock block)
        {
            double now = ObstacleClock.Now;
            for (int e = 0; e < codes.Length; e++)
            {
                bool live = Live(e, now);
                block.U8(live ? codes[e] : RoyalWardrobeRules.ShakeNone);
                block.U8(live ? RoyalWardrobeRules.ShakeTick(times[e]) : 0);
            }
        }

        // Not the host: the host's live shakes, each at its landing's time on the shared clock.
        public void ReadNet(ref NetBlock block)
        {
            double now = ObstacleClock.Now;
            for (int e = 0; e < codes.Length; e++)
            {
                int code = block.ReadU8(), tick = block.ReadU8();
                if (code == RoyalWardrobeRules.ShakeNone)
                {
                    codes[e] = code;
                    continue;
                }
                double at = RoyalWardrobeRules.ShakeTimeOf(tick, now);
                if (code != codes[e] || System.Math.Abs(at - times[e]) > .05) landers[e] = null;
                codes[e] = code;
                times[e] = at;
            }
        }
    }
}
