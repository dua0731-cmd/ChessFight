using System;
using System.Collections.Generic;
using ChessFight.Gameplay;
using ChessFight.ProtectKing;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // The Royal Alchemy Lab's devices (왕실 연금술실, R1122 grey box): every one a pure function of the shared obstacle clock
    // (RoyalAlchemyLabTimes), so every PC shows the same; only what they do to pawns is judged by the PC that moves them
    // (ObstacleClock.Authority). The numbers are alchemy_lab_layout.py's (ArtSource/PawnRush/RoyalAlchemyLab); from the grey
    // box on, these are the ones that count. No pieces (the user, 12-16): bellows on a cam shaft, pipe joints on piston rods,
    // a valve board and its gauge, a beam pump, copper pot stills, the helmet's steam vents. Steam, foam and smoke are
    // pictures drawn here, never modelled.
    public static class RoyalAlchemyLabTimes
    {
        public static double Mod(double a, double n) { double r = a % n; return r < 0.0 ? r + n : r; }

        // ① Bellows wind (the stem pipe): each bellows blows `Gust` s every `GustCycle` s, the second `GustCycle / 2` later;
        // its leather swells `GustTell` s first. The wind carries a pawn west at `GustDrift` m/s (x `GustAir` in the air).
        // Grey box, 12-20 (the user: "풀무 바람 난이도를 낮춰"; was 1.2 s of 6.5 m/s every 4 s, 1 s of warning - further than
        // the 6 m walk is wide): a gust now carries a pawn standing still half the walk (3 m), a runner leaning into it
        // (2.5 m/s) 0.5 m and a sprinter (3.6 m/s) not at all, and the leather swells 1.2 s before it.
        public const double GustCycle = 5.0, Gust = 1.0, GustTell = 1.2;
        public static readonly double[] GustOffset = { 0.0, 2.5 };
        public const float GustDrift = 3f, GustAir = 1.2f;
        public static double GustPhase(int bellows, double t) => Mod(t - GustOffset[bellows], GustCycle);
        public static bool GustOn(int bellows, double t) => GustPhase(bellows, t) < Gust;
        public static bool GustTelling(int bellows, double t) => GustPhase(bellows, t) >= GustCycle - GustTell;

        // ② Sliding pipe joints (the west pipe bridge): joint k (0 by the cauldron's plate .. 5 by the athanor) is open
        // `JointOpen` s every `JointCycle` s; the athanor's end opens first and each next one `JointStep` s later - a wave
        // running towards the walker. The sleeve creeps `JointTell` s before it slides.
        public const double JointCycle = 2.6, JointOpen = 1.2, JointStep = 0.5, JointTell = 0.5;
        public const int Joints = 6;
        public static double JointPhase(int k, double t) => Mod(t - (Joints - 1 - k) * JointStep, JointCycle);
        public static bool JointOpenAt(int k, double t) => JointPhase(k, t) < JointOpen;
        public static bool JointTelling(int k, double t) => JointPhase(k, t) >= JointCycle - JointTell;

        // ③ ⑤ The steam jumps (grey box, 12-20, the user: "박자원을 슈퍼 점프로 바꿔" - they were beat circles that sent the
        // first three in up a pipe): every `Beat` s (③ at phase 0, ⑤ half a beat later) the steam under a circle throws
        // everyone standing on it onto the next floor, the arc `JumpClearance` m over the landing at its top, each landing
        // `JumpSpread` of as far from the spot as they stood from the circle's middle; a circle steams `Smoke` s first.
        public const double Beat = 10.0, Pulse = 5.0, Smoke = 1.0;
        public const double BeatPhase3 = 0.0, BeatPhase5 = 5.0;
        public const float JumpClearance = 1.6f, JumpSpread = .35f;
        // ⑦ The pressure fork (grey box v0.3, 12-20; the user chose "A 압력 갈래로" for "갈래 관 ... 뭘 해야 할 지 잘 모르고 무슨
        // 목적인지 모를 것 같아"): the forked circles are steam jumps too, each row every `Pulse` s. The landing's strong one
        // throws `ForkClearance` m over the tank's lid at its top (a long, slow arc: the circles are 20 - 31 m from the tank),
        // the tank's strong one `TankClearance` m over the flask's landing (under the beak pipe, 0.76 m to spare). A weak one
        // throws as high and comes back to its floor's height short of it, in the air, and on into the store. Row 2 throws
        // 1 s after row 1, before row 1's pawns come down on the lid (1.92 s): the rows' arcs never meet.
        public const double RowPhase1 = 0.0, RowPhase2 = 1.0;
        public const float ForkClearance = 4.5f, TankClearance = 2.0f;
        public static long Fires(double period, double phase, double t) => (long)Math.Floor((t - phase) / period);
        public static double SinceFire(double period, double phase, double t) => Mod(t - phase, period);

        // ④ The cooling worm: the beam pump sends a hot slug up the worm every `PumpCycle` s at `SlugV` m/s; it is on the
        // worm from phase 0 until its tail has passed the top. The beam comes down over the last `BeamDown` s of a cycle.
        public const double PumpCycle = 3.0, SlugV = 2.0, SlugLen = 0.6, BeamDown = 0.6;
        public const float Worm = 4.4f;
        // The slug's middle above the worm's foot, or NaN when there is none on the worm.
        public static float Slug(double t)
        {
            double p = Mod(t, PumpCycle), h = p * SlugV - SlugLen * .5;
            return h > Worm + SlugLen * .5 ? float.NaN : (float)h;
        }

        // ⑤ Pot stills: pot k boils over every `PotCycle` s, `PotStagger` s after pot k - 1, foaming `Foam` s; its lid
        // rattles `PotTell` s first. The foam throws anyone within `FoamReach` m (level, from the pot's middle) off the top.
        public const double PotCycle = 6.0, PotStagger = 2.0, PotTell = 1.5, Foam = 2.0;
        public const float FoamReach = 3.2f;
        public static double PotPhase(int k, double t) => Mod(t - k * PotStagger, PotCycle);
        public static bool Foaming(int k, double t) => PotPhase(k, t) < Foam;
        public static bool PotTelling(int k, double t) => PotPhase(k, t) >= PotCycle - PotTell;

        // ⑥ The helmet lid: every `LidCycle` s a ring of steam blows out of the neck's vents and spreads over the top deck
        // at `RingSpeed` m/s, `RingLow` .. `RingHigh` m over it (a dive goes under); a soot ring shows `LidTell` s first.
        public const double LidCycle = 2.5, LidTell = 1.0;
        public const float RingSpeed = 6f, RingLow = 1.0f, RingHigh = 1.5f, RingBand = .45f;
        // The ring's radius from the still's axis, or NaN while there is none (it starts at the neck, 4 m, and dies past the
        // deck's edge, 8 m).
        public static float Ring(double t)
        {
            float r = RoyalAlchemyLabBuilder.NeckR + (float)Mod(t, LidCycle) * RingSpeed;
            return r > RoyalAlchemyLabBuilder.DeckR1 + .8f ? float.NaN : r;
        }
        public static bool LidTelling(double t) => Mod(t, LidCycle) >= LidCycle - LidTell;
        public static long RingIndex(double t) => (long)Math.Floor(t / LidCycle);
    }

    // A device that shows where the shared clock puts it, in Edit mode too (the validation's pictures).
    public interface IAlchemyPicture
    {
        void PosePicture(double time);
    }

    // ------------------------------------------------------------------ ① the bellows wind

    // One bellows and the half of the stem pipe it blows across. While it blows, everyone in its box (the walk and the
    // bellows' side) is carried west - out of the wind only right behind a post's shield plate (`lee`: x lee.x .. lee.y,
    // within lee.z of a post). The leather swells before a gust; streaks show over the walk while it blows.
    public sealed class BellowsWind : MonoBehaviour, IAlchemyPicture
    {
        [SerializeField] int bellows;
        [SerializeField] Transform space, leather;
        [SerializeField] GameObject streaks;
        [SerializeField] Vector3 boxMin, boxMax, lee;
        [SerializeField] float[] posts;

        static readonly Collider[] found = new Collider[256];
        readonly HashSet<ImportedObstacleActor> visited = new HashSet<ImportedObstacleActor>();
        public int Carried { get; private set; }

        public void Configure(int which, Transform frame, Transform swelling, GameObject streakGroup, Vector3 min, Vector3 max, float[] postsZ,
                              float leeX0, float leeX1, float leeHalf)
        {
            bellows = which; space = frame; leather = swelling; streaks = streakGroup;
            boxMin = min; boxMax = max; posts = postsZ; lee = new Vector3(leeX0, leeX1, leeHalf);
        }

        public bool Blowing => RoyalAlchemyLabTimes.GustOn(bellows, ObstacleClock.Now);

        // Whether a point in the section's frame is behind a shield plate.
        public bool InLee(Vector3 local)
        {
            if (local.x < lee.x || local.x > lee.y) return false;
            foreach (float z in posts) if (Mathf.Abs(local.z - z) <= lee.z) return true;
            return false;
        }

        void Update() => PosePicture(ObstacleClock.Now);

        public void PosePicture(double time)
        {
            bool on = RoyalAlchemyLabTimes.GustOn(bellows, time);
            if (streaks != null && streaks.activeSelf != on) streaks.SetActive(on);
            if (leather == null) return;
            // Swells over the tell, empties as it blows.
            double p = RoyalAlchemyLabTimes.GustPhase(bellows, time);
            float swell = RoyalAlchemyLabTimes.GustTelling(bellows, time)
                ? (float)((p - (RoyalAlchemyLabTimes.GustCycle - RoyalAlchemyLabTimes.GustTell)) / RoyalAlchemyLabTimes.GustTell)
                : on ? 1f - (float)(p / RoyalAlchemyLabTimes.Gust) : 0f;
            leather.localScale = new Vector3(1f + .45f * swell, 1f + .25f * swell, 1f);
        }

        void FixedUpdate()
        {
            if (!Blowing || !ObstacleClock.Authority || space == null) return;
            Vector3 centre = space.TransformPoint((boxMin + boxMax) * .5f), half = (boxMax - boxMin) * .5f;
            int n = Physics.OverlapBoxNonAlloc(centre, half, found, space.rotation, ~0, QueryTriggerInteraction.Ignore);
            var way = space.TransformDirection(Vector3.left);
            visited.Clear();
            for (int i = 0; i < n; i++)
            {
                var actor = ImportedObstacleActor.Find(found[i]);
                if (actor == null || !actor.CanReceiveObstacle || !visited.Add(actor)) continue;
                if (InLee(space.InverseTransformPoint(actor.Position))) continue;
                float speed = RoyalAlchemyLabTimes.GustDrift * (actor.Grounded ? 1f : RoyalAlchemyLabTimes.GustAir);
                if (!actor.Blow(way * speed)) actor.Accelerate(way * 14f, speed, Time.fixedDeltaTime);
                Carried++;
            }
        }
    }

    // ------------------------------------------------------------------ ② a sliding pipe joint

    // One joint of the west pipe bridge: a 1.4 m floor piece that slides down into the pipe (its collider off) while the
    // clock has it open, and creeps along the bridge just before.
    public sealed class PipeJoint : MonoBehaviour, IAlchemyPicture
    {
        [SerializeField] int joint;
        [SerializeField] Vector3 home, along;
        [SerializeField] Collider floor;

        public int Index => joint;
        public bool Open => floor != null && !floor.enabled;

        public void Configure(int k, Vector3 at, Vector3 alongBridge, Collider piece)
        {
            joint = k; home = at; along = alongBridge; floor = piece;
        }

        void FixedUpdate()
        {
            if (floor != null) floor.enabled = !RoyalAlchemyLabTimes.JointOpenAt(joint, ObstacleClock.Now);
        }

        void Update() => Pose(ObstacleClock.Now);

        public void PosePicture(double time)
        {
            if (floor != null) floor.enabled = !RoyalAlchemyLabTimes.JointOpenAt(joint, time);
            Pose(time);
        }

        void Pose(double time)
        {
            Vector3 off = Vector3.zero;
            if (RoyalAlchemyLabTimes.JointOpenAt(joint, time))
            {
                // Slides 1.4 m along and down into the pipe, back up at the end of its open time.
                double p = RoyalAlchemyLabTimes.JointPhase(joint, time);
                float k = Mathf.Clamp01((float)Math.Min(p, RoyalAlchemyLabTimes.JointOpen - p) / .15f);
                off = along * (.2f + 1.2f * k) + Vector3.down * (.7f * k);
            }
            else if (RoyalAlchemyLabTimes.JointTelling(joint, time)) off = along * .2f;
            transform.localPosition = home + off;
        }
    }

    // ------------------------------------------------------------------ ③ ⑤ ⑦ a steam jump

    // A circle on a floor over a steam pipe (grey box, 12-20; the user: "박자원을 슈퍼 점프로 바꿔"). Every `period` s (at
    // `phase`), as the valve board's gauge reaches its red mark, the steam throws everyone standing on it onto the next
    // floor: a clean arc (LaunchPad.ArcVelocity, peaking `clearance` m over the landing) onto `landing` plus JumpSpread of
    // how far from the circle's middle each stood, so a full circle comes down as a small crowd - not on one spot, not off
    // the floor's edge. Only this PC's bodies (a network puppet is moved by the host; ILaunchable ignores it there too). The
    // circle steams a little over the last Smoke s and a white column stands on it as it throws (pictures).
    // ⑦ The pressure fork's circles are these too: ForkPipes makes all but one of each row weak (Aim), and a weak one throws
    // as high but short, onto `weakTo` - a point in the air at its floor's height, past every floor's edge - and the fall
    // goes on into the store. Its column is half as tall: it looks like the others until it has thrown.
    public sealed class SteamJump : MonoBehaviour, IAlchemyPicture
    {
        public const float Tall = 2.6f, Burst = .7f, WeakBurst = .45f;

        [SerializeField] Transform space, steam;
        [SerializeField] float radius = 1.7f, period = 10f, phase, clearance = RoyalAlchemyLabTimes.JumpClearance;
        [SerializeField] Vector3 floorAt, landing, weakTo;
        [SerializeField] bool weak;

        long lastFire = long.MinValue;
        readonly List<ILaunchable> going = new List<ILaunchable>();

        public event Action<SteamJump, int> Fired;
        public int Thrown { get; private set; }
        public Vector3 FloorAt => floorAt;
        public Vector3 Landing => landing;
        public Vector3 WeakTo => weakTo;
        public bool Weak => weak;
        public float Clearance => clearance;
        public Vector3 Steam => steam != null ? steam.localScale : Vector3.zero;
        public float Radius => radius;
        public float Period => period;
        public float Phase => phase;

        public void Configure(Transform frame, Vector3 floor, float size, float every, float at, Vector3 to, Transform steamColumn,
                              float overLanding = RoyalAlchemyLabTimes.JumpClearance)
        {
            space = frame; floorAt = floor; radius = size; period = every; phase = at; landing = to; steam = steamColumn;
            clearance = overLanding;
        }

        // ⑦ Strong (throws onto `landing`) or weak (throws as high, onto `shortTo` in the air).
        public void Aim(bool isWeak, Vector3 shortTo)
        {
            weak = isWeak; weakTo = shortTo;
        }

        // Where a pawn whose feet are at `from` (the section's frame) comes down (strong) or is aimed at (weak).
        public Vector3 LandingFor(Vector3 from) => TargetFor(from, weak);

        public Vector3 TargetFor(Vector3 from, bool weakOne)
        {
            Vector3 off = from - floorAt;
            off.y = 0f;
            return (weakOne ? weakTo : landing) + off * RoyalAlchemyLabTimes.JumpSpread;
        }

        // The throw for feet at `from` (the section's frame), as a velocity in the section's frame.
        public Vector3 ThrowFor(Vector3 from) => ThrowFor(from, weak);

        public Vector3 ThrowFor(Vector3 from, bool weakOne) =>
            LaunchPad.ArcVelocity(from, TargetFor(from, weakOne), clearance, -Physics.gravity.y);

        void Update() => PosePicture(ObstacleClock.Now);

        public void PosePicture(double time)
        {
            if (steam == null) return;
            double s = RoyalAlchemyLabTimes.SinceFire(period, phase, time), before = period - s;
            bool burst = s < Burst, wisp = before <= RoyalAlchemyLabTimes.Smoke;
            if (steam.gameObject.activeSelf != (burst || wisp)) steam.gameObject.SetActive(burst || wisp);
            if (burst)
            {
                float k = (float)(s / Burst);
                steam.localScale = new Vector3(1f - .2f * k, Mathf.Lerp(7f, 3f, k) * (weak ? WeakBurst : 1f), 1f - .2f * k);
            }
            else if (wisp)
            {
                float k = 1f - (float)(before / RoyalAlchemyLabTimes.Smoke);
                steam.localScale = new Vector3(.35f + .15f * k, .4f + .8f * k, .35f + .15f * k);
            }
        }

        void FixedUpdate()
        {
            long fire = RoyalAlchemyLabTimes.Fires(period, phase, ObstacleClock.Now);
            bool due = lastFire != long.MinValue && fire > lastFire;
            lastFire = fire;
            if (due && ObstacleClock.Authority && space != null) Fire();
        }

        void Fire()
        {
            going.Clear();
            Vector3 c = space.TransformPoint(floorAt);
            foreach (var driver in YardKit.CharactersNear(c + Vector3.up * 1f, radius + 1.6f))
            {
                var hips = driver.FollowTarget;
                if (hips == null) continue;
                var body = hips.GetComponent<Rigidbody>();
                if (body != null && body.isKinematic) continue;   // a puppet: the host moves it
                var at = space.InverseTransformPoint(hips.position) - floorAt;
                if (new Vector2(at.x, at.z).magnitude > radius || at.y < -.4f || at.y > Tall) continue;
                var launch = driver as ILaunchable ?? (driver as Component)?.GetComponentInParent<ILaunchable>();
                if (launch != null && !going.Contains(launch)) going.Add(launch);
            }
            foreach (var launch in going)
            {
                Vector3 from = space.InverseTransformPoint(launch.LaunchFrom);
                launch.Launch(space.TransformDirection(ThrowFor(from)));
            }
            Thrown += going.Count;
            Fired?.Invoke(this, going.Count);
        }
    }

    // The valve board's gauge by a steam jump: the needle climbs to the red mark as the beat comes (a picture).
    public sealed class ValveGauge : MonoBehaviour, IAlchemyPicture
    {
        [SerializeField] Transform needle, wheel;
        [SerializeField] float period = 10f, phase;

        public void Configure(Transform gaugeNeedle, Transform valveWheel, float every, float at)
        {
            needle = gaugeNeedle; wheel = valveWheel; period = every; phase = at;
        }

        void Update() => PosePicture(ObstacleClock.Now);

        public void PosePicture(double time)
        {
            float k = (float)(RoyalAlchemyLabTimes.SinceFire(period, phase, time) / period);
            if (needle != null) needle.localRotation = Quaternion.Euler(0f, 0f, 135f - 270f * k);
            if (wheel != null) wheel.localRotation = Quaternion.Euler(0f, 0f, -360f * k);
        }
    }

    // ------------------------------------------------------------------ ④ the cooling worm

    // The worm's climbing face (orange, held) on the east athanor and the beam pump on the bridge: a slug of hot metal
    // climbs the face every PumpCycle s; a climber whose hands it reaches lets go (IHitReceiver.ApplyHit with `drop`, the
    // only hit a hanging pawn takes) and drops to the landing at its foot. Only the hands (the top of the climber's body):
    // a slug passing the hanging legs would leave no window at all - it climbs at 2 m/s, a pawn at 1.2 m/s (grey box: the
    // design's "덩어리가 손에 닿으면 손을 놓는다"). Nobody standing at the foot is touched.
    public sealed class CoolingWorm : MonoBehaviour, IAlchemyPicture
    {
        // How far the slug's middle may be from a climber's top for the slug to be at the hands.
        public const float AtHands = (float)RoyalAlchemyLabTimes.SlugLen * .5f + .25f;

        [SerializeField] Transform space, slug, beam;
        [SerializeField] Vector3 foot, outward;
        [SerializeField] float width = 2.4f;

        static readonly Collider[] found = new Collider[256];
        static readonly List<Collider> parts = new List<Collider>();
        readonly HashSet<ImportedObstacleActor> shaken = new HashSet<ImportedObstacleActor>();
        long shakenSlug = long.MinValue;
        public int Dropped { get; private set; }

        public void Configure(Transform frame, Vector3 faceFoot, Vector3 faceOut, float faceWidth, Transform slugPicture, Transform pumpBeam)
        {
            space = frame; foot = faceFoot; outward = faceOut.normalized; width = faceWidth; slug = slugPicture; beam = pumpBeam;
        }

        void Update() => PosePicture(ObstacleClock.Now);

        public void PosePicture(double time)
        {
            float h = RoyalAlchemyLabTimes.Slug(time);
            if (slug != null)
            {
                bool on = !float.IsNaN(h);
                if (slug.gameObject.activeSelf != on) slug.gameObject.SetActive(on);
                if (on) slug.localPosition = foot + Vector3.up * Mathf.Clamp(h, 0f, RoyalAlchemyLabTimes.Worm) + outward * .3f;
            }
            if (beam != null)
            {
                double p = RoyalAlchemyLabTimes.Mod(time, RoyalAlchemyLabTimes.PumpCycle), down = RoyalAlchemyLabTimes.PumpCycle - RoyalAlchemyLabTimes.BeamDown;
                float k = p >= down ? (float)((p - down) / RoyalAlchemyLabTimes.BeamDown) : p < .4 ? 1f - (float)(p / .4) : 0f;
                beam.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(12f, -14f, k));
            }
        }

        void FixedUpdate()
        {
            double now = ObstacleClock.Now;
            float h = RoyalAlchemyLabTimes.Slug(now);
            if (float.IsNaN(h) || !ObstacleClock.Authority || space == null) return;
            long index = (long)Math.Floor(now / RoyalAlchemyLabTimes.PumpCycle);
            if (index != shakenSlug) { shaken.Clear(); shakenSlug = index; }
            // Everyone on the worm's face (a box over all of it, out as far as a climber's body reaches) who is off the
            // ground and whose top is at the slug.
            var turn = space.rotation * Quaternion.LookRotation(outward, Vector3.up);
            Vector3 centre = space.TransformPoint(foot + Vector3.up * (RoyalAlchemyLabTimes.Worm * .5f) + outward * .6f);
            int n = Physics.OverlapBoxNonAlloc(centre, new Vector3(width * .5f, RoyalAlchemyLabTimes.Worm * .5f + 1f, .6f), found, turn, ~0, QueryTriggerInteraction.Ignore);
            float at = space.TransformPoint(foot + Vector3.up * h).y;
            for (int i = 0; i < n; i++)
            {
                var actor = ImportedObstacleActor.Find(found[i]);
                if (actor == null || !actor.CanReceiveObstacle || shaken.Contains(actor) || actor.Grounded) continue;
                if (Mathf.Abs(Top(actor.gameObject) - at) > AtHands) continue;
                shaken.Add(actor);
                actor.AddObstacleHit(space.TransformDirection(outward * 1.5f + Vector3.down * .5f), .5f);
                Dropped++;
            }
        }

        // The highest point of a character's solid parts (a climber's hands).
        static float Top(GameObject owner)
        {
            float top = float.NegativeInfinity;
            if (owner == null) return top;
            owner.GetComponentsInChildren(false, parts);
            foreach (var c in parts) if (c.enabled && !c.isTrigger) top = Mathf.Max(top, c.bounds.max.y);
            return top;
        }
    }

    // ------------------------------------------------------------------ ⑤ a pot still

    // A copper pot by the east athanor's ring walk: it boils over every PotCycle s and its foam throws anyone within reach
    // off the athanor's top (outwards from the athanor); the lid rattles first. Foam is a picture.
    public sealed class PotStill : MonoBehaviour, IAlchemyPicture
    {
        [SerializeField] int pot;
        [SerializeField] Transform space, lid, foam;
        [SerializeField] Vector3 centre, towerCentre;
        [SerializeField] float top;

        static readonly Collider[] found = new Collider[256];
        readonly HashSet<ImportedObstacleActor> thrown = new HashSet<ImportedObstacleActor>();
        long thrownFoam = long.MinValue;
        public int Thrown { get; private set; }

        public void Configure(int k, Transform frame, Vector3 potCentre, Vector3 athanor, float walkTop, Transform rattle, Transform foamPicture)
        {
            pot = k; space = frame; centre = potCentre; towerCentre = athanor; top = walkTop; lid = rattle; foam = foamPicture;
        }

        void Update() => PosePicture(ObstacleClock.Now);

        public void PosePicture(double time)
        {
            if (lid != null)
            {
                bool rattle = RoyalAlchemyLabTimes.PotTelling(pot, time);
                float jig = rattle ? Mathf.Abs(Mathf.Sin((float)time * 40f)) * .18f : 0f;
                lid.localPosition = new Vector3(lid.localPosition.x, jig, lid.localPosition.z);
            }
            if (foam != null)
            {
                bool on = RoyalAlchemyLabTimes.Foaming(pot, time);
                if (foam.gameObject.activeSelf != on) foam.gameObject.SetActive(on);
                if (on)
                {
                    float k = Mathf.Clamp01((float)(RoyalAlchemyLabTimes.PotPhase(pot, time) / .3));
                    foam.localScale = new Vector3(RoyalAlchemyLabTimes.FoamReach * 2f * k, .5f + .6f * k, RoyalAlchemyLabTimes.FoamReach * 2f * k);
                }
            }
        }

        void FixedUpdate()
        {
            double now = ObstacleClock.Now;
            if (!RoyalAlchemyLabTimes.Foaming(pot, now) || !ObstacleClock.Authority || space == null) return;
            long index = (long)Math.Floor((now - pot * RoyalAlchemyLabTimes.PotStagger) / RoyalAlchemyLabTimes.PotCycle);
            if (index != thrownFoam) { thrown.Clear(); thrownFoam = index; }
            Vector3 c = space.TransformPoint(centre);
            int n = Physics.OverlapSphereNonAlloc(c + Vector3.up * 1f, RoyalAlchemyLabTimes.FoamReach + 1f, found, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var actor = ImportedObstacleActor.Find(found[i]);
                if (actor == null || !actor.CanReceiveObstacle || thrown.Contains(actor)) continue;
                var at = space.InverseTransformPoint(actor.Position);
                if (new Vector2(at.x - centre.x, at.z - centre.z).magnitude > RoyalAlchemyLabTimes.FoamReach || at.y < top - .5f || at.y > top + 2.5f) continue;
                var away = new Vector3(at.x - towerCentre.x, 0f, at.z - towerCentre.z);
                away = away.sqrMagnitude > 1e-4f ? away.normalized : Vector3.right;
                thrown.Add(actor);
                actor.AddObstacleHit(space.TransformDirection(away * 7f + Vector3.up * 2.5f), .8f);
                Thrown++;
            }
        }
    }

    // ------------------------------------------------------------------ ⑥ the helmet lid

    // The helmet's lid rattles and a ring of steam blows out of the neck's vents over the top deck every LidCycle s, at
    // 1 - 1.5 m: it hits a standing pawn (off the deck, outwards) and passes over one that dives. Not on the landing's side
    // (no vents from 112 to 140 degrees), nor round checkpoint 9 (`quietFrom` .. `quietTo`: the vents shut there, so whoever
    // comes back is not knocked off at once). A soot ring shows on the deck first. The ring and the soot are pictures.
    public sealed class HelmetLid : MonoBehaviour, IAlchemyPicture
    {
        [SerializeField] Transform space, lid, ring, soot;
        [SerializeField] Vector3 axis;          // the still's axis at the deck's height (section frame)
        [SerializeField] float steamFrom = 140f, steamTo = 262f, quietFrom = 202f, quietTo = 222f;
        [SerializeField] Transform[] puffs;

        static readonly Collider[] found = new Collider[512];
        readonly HashSet<ImportedObstacleActor> hit = new HashSet<ImportedObstacleActor>();
        long hitRing = long.MinValue;
        public int Hits { get; private set; }

        public void Configure(Transform frame, Vector3 deckAxis, float from, float to, float shutFrom, float shutTo, Transform rattle, Transform ringGroup,
                              Transform[] ringPuffs, Transform sootRing)
        {
            space = frame; axis = deckAxis; steamFrom = from; steamTo = to; quietFrom = shutFrom; quietTo = shutTo;
            lid = rattle; ring = ringGroup; puffs = ringPuffs; soot = sootRing;
        }

        // Whether a level direction (degrees anticlockwise from east about the still) is on the vents' side.
        public bool Steamed(float degrees)
        {
            float d = Mathf.Repeat(degrees, 360f);
            return d >= steamFrom && d <= steamTo && (d < quietFrom || d > quietTo);
        }

        void Update() => PosePicture(ObstacleClock.Now);

        public void PosePicture(double time)
        {
            bool tell = RoyalAlchemyLabTimes.LidTelling(time);
            if (lid != null) lid.localPosition = new Vector3(lid.localPosition.x, tell ? Mathf.Abs(Mathf.Sin((float)time * 30f)) * .35f : 0f, lid.localPosition.z);
            if (soot != null && soot.gameObject.activeSelf != tell) soot.gameObject.SetActive(tell);
            float r = RoyalAlchemyLabTimes.Ring(time);
            bool on = !float.IsNaN(r);
            if (ring != null && ring.gameObject.activeSelf != on) ring.gameObject.SetActive(on);
            if (!on || puffs == null) return;
            float shut = Mathf.Max(0f, quietTo - quietFrom), span = steamTo - steamFrom - shut;
            for (int i = 0; i < puffs.Length; i++)
            {
                // Spread over the vents' side, past the shut ones.
                float d = steamFrom + span * (i + .5f) / puffs.Length;
                if (d >= quietFrom) d += shut;
                d *= Mathf.Deg2Rad;
                puffs[i].localPosition = new Vector3(axis.x + r * Mathf.Cos(d), axis.y + (RoyalAlchemyLabTimes.RingLow + RoyalAlchemyLabTimes.RingHigh) * .5f, axis.z + r * Mathf.Sin(d));
            }
        }

        void FixedUpdate()
        {
            double now = ObstacleClock.Now;
            float r = RoyalAlchemyLabTimes.Ring(now);
            if (float.IsNaN(r) || !ObstacleClock.Authority || space == null) return;
            long index = RoyalAlchemyLabTimes.RingIndex(now);
            if (index != hitRing) { hit.Clear(); hitRing = index; }
            float low = RoyalAlchemyLabTimes.RingLow, high = RoyalAlchemyLabTimes.RingHigh;
            Vector3 centre = space.TransformPoint(axis + Vector3.up * ((low + high) * .5f));
            float reach = RoyalAlchemyLabBuilder.DeckR1 + 1.5f;
            int n = Physics.OverlapBoxNonAlloc(centre, new Vector3(reach, (high - low) * .5f, reach), found, space.rotation, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var actor = ImportedObstacleActor.Find(found[i]);
                if (actor == null || !actor.CanReceiveObstacle || hit.Contains(actor)) continue;
                var at = space.InverseTransformPoint(found[i].bounds.center) - axis;
                float d = new Vector2(at.x, at.z).magnitude;
                if (Mathf.Abs(d - r) > RoyalAlchemyLabTimes.RingBand || !Steamed(Mathf.Atan2(at.z, at.x) * Mathf.Rad2Deg)) continue;
                hit.Add(actor);
                var away = new Vector3(at.x, 0f, at.z) / Mathf.Max(d, .01f);
                actor.AddObstacleHit(space.TransformDirection(away * 6.5f + Vector3.up * 2f), 1f);
                Hits++;
            }
        }
    }
}
