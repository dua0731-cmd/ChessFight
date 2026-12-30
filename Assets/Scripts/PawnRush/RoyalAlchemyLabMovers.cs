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
        // Grey box v0.4 (12-28, the user: "슈퍼 점프를 한 후 착지를 해야 하는데 미끄러져서 낙하 되는 경우가 많아 딱 착지 하게 해줘"): a pawn is
        // carried along its arc and set down on its feet with no speed left (SteamJump), so they may come down further apart.
        public const double Beat = 10.0, Pulse = 5.0, Smoke = 1.0;
        public const double BeatPhase3 = 0.0, BeatPhase5 = 5.0;
        public const float JumpClearance = 1.6f, JumpSpread = .55f;
        // ⑦ The pressure fork (grey box v0.3, 12-20; the user chose "A 압력 갈래로"), laid out in one line in v0.4 (12-28, the user:
        // "플레이어가 냉각 통으로 가야 할 지 출구 쪽으로 가는 건지 명확하지 않아 ... 난이도는 좀 있으면서 어디로 가는지는 명확하게"): circles ->
        // the cooling tank -> the exit straight behind it. Each row throws every `Pulse` s. The landing's strong one (hidden, the
        // same all round) throws `ForkClearance` m over the tank's lid at its top, the lid's `TankClearance` m over the flask's
        // landing. A weak one throws as high and comes back to its floor's height short of it, in the air, and on into the store.
        // On the lid nothing is hidden: the pressure goes to another circle at every throw and shows itself `TankTell` s before
        // (gold rim, tall steam). Row 2 throws 4.5 s after row 1: row 1's pawns stand on the lid by then (1.6 s), and see it.
        public const double RowPhase1 = 0.0, RowPhase2 = 4.5, TankTell = 1.4;
        public const float ForkClearance = 3f, TankClearance = 2.0f;
        public static long Fires(double period, double phase, double t) => (long)Math.Floor((t - phase) / period);
        public static double SinceFire(double period, double phase, double t) => Mod(t - phase, period);

        // ⑦ The exit's spout (12-29, the user: "바닥에 있는 연기나 잔여물이 가운데 증류관을 타고 올라가서 투구 뚜껑이랑 이 출구 쪽에 발사되는 연출 ...
        // 북쪽 출구 쪽 발사 타이밍은 평소에도 플레이어들한테 보여주는데 만약 북쪽 출구에 도달하는 플레이어가 있으면 그때 10명중 7명 정도는 맞게끔"): a charge
        // leaves the floor every `Pulse` s, climbs the still's neck (`SpoutClimb` s before it is out), passes the helmet's valve
        // (`SpoutPipe` s before, with every other rattle of the lid) and runs down the beak pipe to the spout over the exit's
        // gold ring, which blows for `SpoutOn` s. The lid's throws come down there 0.1 s before (4.5 s + 1.28 in the air), so whoever
        // comes with a full charge is caught, and three charges of ten are spent at the valve: the spout only coughs.
        public const double SpoutPhase = .95, SpoutOn = .8, SpoutPipe = 3.45, SpoutClimb = 6.0;
        public static long Spout(double t) => Fires(Pulse, SpoutPhase, t);
        public static bool SpoutFull(long n)
        {
            long k = (n % 10 + 10) % 10;
            return k != 2 && k != 5 && k != 9;
        }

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
        // rattles `PotTell` s first. The froth wells out to `FoamReach` m (level, from the pot's middle) and throws whoever
        // it touches off the top.
        public const double PotCycle = 6.0, PotStagger = 2.0, PotTell = 1.5, Foam = 2.0;
        public const float FoamReach = 3.2f;
        public static double PotPhase(int k, double t) => Mod(t - k * PotStagger, PotCycle);
        public static bool Foaming(int k, double t) => PotPhase(k, t) < Foam;
        public static bool PotTelling(int k, double t) => PotPhase(k, t) >= PotCycle - PotTell;

        // How high the froth stands (m over the walk) `d` m level from the pot's middle, `t` s after it boiled: the picture's
        // own shape (AlchemyBoil.shader's Skin, without its bubbles), so change both together. It wells out in .3 s, stands
        // highest at the pot's mouth and as a .65 - .8 m tongue further out; 0 beyond it. 12-29, the user: "증류 단지 판정
        // 상자를 저 연출에 맞게" (it threw whoever was within 3.2 m, up to 2.5 m in the air).
        public static float FoamHeight(float d, float t, float stretch = 1f)
        {
            float reach = Mathf.Max(FoamReach * stretch * Mathf.Clamp01(t / .3f), 1.6f);
            if (d >= reach) return 0f;
            float y;
            if (d < 1.56f)
            {
                float q = Mathf.Clamp01((d - .90f) / .66f);
                y = Mathf.Lerp(1.92f, .74f, q * q * q * q);
            }
            else
            {
                float q = (d - 1.56f) / (reach - 1.56f), lip = (q - .84f) / .13f;
                y = (.74f * Mathf.Pow(1f - q, 1.6f) + .40f + .32f * Mathf.Exp(-lip * lip)) * Mathf.Sqrt(Mathf.Clamp01(1f - Mathf.Pow(q, 9f)));
            }
            return y * Mathf.Clamp01(t / .12f);
        }

        // Whether the froth touches a pawn whose middle is `d` m from the pot's and whose feet are `feet` m over the walk:
        // its side reaches `FoamBody` m nearer, and a film thinner than `FoamFilm` m does nothing.
        public const float FoamBody = .2f, FoamFilm = .12f;
        public static bool FoamTouches(float d, float feet, float t, float stretch = 1f)
        {
            float high = FoamHeight(Mathf.Max(0f, d - FoamBody), t, stretch);
            return high > FoamFilm && feet < high;
        }

        // Out towards the athanor's rim the froth runs on over the edge (12-30, the user: "증류 단지 끝 부분으로 가면 한 번도
        // 안걸리고 계속 갈 수 있어서 끝까지 다게 해줘": the walk's outer half metre lay past every pot's 3.2 m). How many times
        // FoamReach it runs along (dx, dz) from a pot's middle, that middle (px, pz) from its tower's, `rim` the tower's
        // radius: to `FoamOver` m past the edge within 45 degrees of straight out, as before beyond 75 degrees.
        // AlchemyBoil.shader's Skin has the same: change both together.
        public const float FoamOver = .25f;
        public static float FoamStretch(float dx, float dz, float px, float pz, float rim)
        {
            float way = Mathf.Sqrt(dx * dx + dz * dz), from = Mathf.Sqrt(px * px + pz * pz);
            if (way < 1e-4f || from < 1e-4f) return 1f;
            float along = (px * dx + pz * dz) / way;
            float weight = Mathf.SmoothStep(0f, 1f, (along / from - .26f) / .45f);
            if (weight <= 0f) return 1f;
            float edge = Mathf.Sqrt(Mathf.Max(0f, along * along + rim * rim - from * from)) - along;
            return 1f + (Mathf.Max(1f, (edge + FoamOver) / FoamReach) - 1f) * weight;
        }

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
    // v0.4 (12-28, the user: "딱 착지 하게 해줘"): thrown and left to itself a pawn came down at 12 m/s and slid three metres on
    // before it stood, off the edge as often as not. Now the steam carries it (IMachineCarry, the flight the jewel workshop's
    // lights use) to the landing, and its legs wait HoldOnLanding s, so a key still held does not run it on.
    // 12-29 ("여전히 슈퍼점프 착지 할 때 너무 딱딱해 물리 작용 적용 시킬 수 있게 해"): it was carried all the way down and set on its feet.
    // Now over the last Brake s the steam only eases it along the floor, down to LandSpeed, and at the floor lets it go with
    // that and all its falling speed: the pawn's own physics lands it, loose for SoftFor s (ISoftLanding: the knees buckle,
    // it pitches on into its way and comes up), safe from a knockdown by the floor. What cannot be carried (a stand-in, whoever
    // a skill or the eagle already carries) and a weak throw are launched as before.
    // ⑦ The pressure fork's circles are these too: ForkPipes makes all but one of each row weak (Aim; WeakAt where that
    // changes from throw to throw), and a weak one throws as high but short, onto `weakTo` - a point in the air at its floor's
    // height, past every floor's edge - and the fall goes on into the store. Its column is as tall as the strong one's until
    // it has thrown somebody (Spent): before v0.4 it was half as tall from the start, and five seconds' wait gave the answer.
    public sealed class SteamJump : MonoBehaviour, IAlchemyPicture
    {
        public const float Tall = 2.6f, Burst = .7f, WeakBurst = .45f;
        public const float HoldOnLanding = .3f, FlightLean = 22f, LostAt = 2.5f;
        // The landing: s before the floor the steam starts to ease off along it, m/s it lets go at, s and share of its stiffness
        // the body is loose for from then, degrees it still leans into the flight as it touches.
        public const float Brake = .4f, LandSpeed = 4.5f, SoftFor = .3f, SoftStiffness = .45f, TouchLean = 8f;
        // ... and then it reels on its feet (12-30, the user: "나는 좀 휘청거리고 그랬으면 좋겠어"): s and degrees.
        public const float ReelFor = 1.4f, ReelDegrees = 40f;
        const float StandHips = .256f, Settle = .35f;   // a standing pawn's hips over its feet; s till the hips are on the arc
        const float Clear = .04f;                       // m the feet fly over the floor they come down on

        [SerializeField] Transform space, steam;
        [SerializeField] float radius = 1.7f, period = 10f, phase, clearance = RoyalAlchemyLabTimes.JumpClearance, tell;
        [SerializeField] Vector3 floorAt, landing, weakTo;
        [SerializeField] bool weak;

        // One on its way (the world's frame): its feet follow from + velocity t - g t² / 2.
        sealed class Rider
        {
            public IMachineCarry carry;
            public IMiniGamePawn legs;
            public Transform hips;
            public Rigidbody body;
            public Vector3 from, velocity, aside, facing;
            public float high, seconds, t;
        }

        long lastFire = long.MinValue;
        readonly List<(ILaunchable launch, ICharacterDriver driver, Transform hips)> going = new List<(ILaunchable, ICharacterDriver, Transform)>();
        readonly List<Rider> riders = new List<Rider>();

        public event Action<SteamJump, int> Fired;
        public int Thrown { get; private set; }
        public int Riding => riders.Count;
        public Vector3 FloorAt => floorAt;
        public Vector3 Landing => landing;
        public Vector3 WeakTo => weakTo;
        public bool Weak => weak;
        public float Clearance => clearance;
        public Vector3 Steam => steam != null ? steam.localScale : Vector3.zero;
        public float Radius => radius;
        public float Period => period;
        public float Phase => phase;
        public float Tell => tell;
        // ⑦ Which throws (counted on the shared clock, RoyalAlchemyLabTimes.Fires) are weak, where that changes; null: `Weak`, always.
        public Func<long, bool> WeakAt { get; set; }
        // ⑦ It has thrown somebody short: everybody may see it is a weak one, so its column is a low one from now on.
        public bool Spent { get; set; }

        public bool WeakOn(long fire) => WeakAt != null ? WeakAt(fire) : weak;
        // Whether this one is on its way along the arc.
        public bool Carries(Transform hips) => riders.Exists(r => r.hips == hips);
        public long NextFire(double time) => RoyalAlchemyLabTimes.Fires(period, phase, time) + 1;
        // ⑦ on the lid: the last `Tell` s before a throw, when the strong circle shows itself.
        public bool Telling(double time) => tell > 0f && period - RoyalAlchemyLabTimes.SinceFire(period, phase, time) <= tell;

        public void Configure(Transform frame, Vector3 floor, float size, float every, float at, Vector3 to, Transform steamColumn,
                              float overLanding = RoyalAlchemyLabTimes.JumpClearance, float showsFor = 0f)
        {
            space = frame; floorAt = floor; radius = size; period = every; phase = at; landing = to; steam = steamColumn;
            clearance = overLanding; tell = showsFor;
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

        // Seconds a strong throw from `from` (the section's frame) is in the air.
        public float SecondsFor(Vector3 from) => LaunchPad.ArcSeconds(landing.y - from.y, clearance, -Physics.gravity.y);

        void Update() => PosePicture(ObstacleClock.Now);

        public void PosePicture(double time)
        {
            if (steam == null) return;
            double s = RoyalAlchemyLabTimes.SinceFire(period, phase, time), before = period - s;
            bool burst = s < Burst, shows = Telling(time) && !WeakOn(NextFire(time)), wisp = before <= RoyalAlchemyLabTimes.Smoke;
            if (steam.gameObject.activeSelf != (burst || shows || wisp)) steam.gameObject.SetActive(burst || shows || wisp);
            if (burst)
            {
                float k = (float)(s / Burst);
                bool low = Spent || WeakAt != null && WeakOn(NextFire(time) - 1);
                steam.localScale = new Vector3(1f - .2f * k, Mathf.Lerp(7f, 3f, k) * (low ? WeakBurst : 1f), 1f - .2f * k);
            }
            else if (shows)
            {
                float k = 1f - (float)(before / tell);
                steam.localScale = new Vector3(.6f + .2f * k, 1.8f + 1.2f * k, .6f + .2f * k);
            }
            else if (wisp)
            {
                float k = 1f - (float)(before / RoyalAlchemyLabTimes.Smoke);
                steam.localScale = tell > 0f ? new Vector3(.35f, .35f + .15f * k, .35f) : new Vector3(.35f + .15f * k, .4f + .8f * k, .35f + .15f * k);
            }
        }

        void FixedUpdate()
        {
            long fire = RoyalAlchemyLabTimes.Fires(period, phase, ObstacleClock.Now);
            bool due = lastFire != long.MinValue && fire > lastFire;
            lastFire = fire;
            // (not this PC's to move any more: its pawns are puppets now, which follow the host's)
            if (!ObstacleClock.Authority) { riders.Clear(); return; }
            CarryOn(Time.fixedDeltaTime);
            if (due && space != null) Fire(WeakOn(fire));
        }

        void OnDisable() => riders.Clear();

        void Fire(bool weakOne)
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
                if (launch != null && !going.Exists(g => g.launch == launch)) going.Add((launch, driver, hips));
            }
            foreach (var (launch, driver, hips) in going)
            {
                Vector3 from = launch.LaunchFrom, v = space.TransformDirection(ThrowFor(space.InverseTransformPoint(from), weakOne));
                if (weakOne || !Carried(driver, hips, from, v)) launch.Launch(v);
            }
            Thrown += going.Count;
            Fired?.Invoke(this, going.Count);
        }

        // Takes it along the arc from now on; false: nothing to carry it by.
        bool Carried(ICharacterDriver driver, Transform hips, Vector3 from, Vector3 v)
        {
            var part = driver as Component;
            var carry = driver as IMachineCarry ?? (part != null ? part.GetComponentInParent<IMachineCarry>() : null);
            var legs = driver as IMiniGamePawn ?? (part != null ? part.GetComponentInParent<IMiniGamePawn>() : null);
            if (carry == null || legs != null && legs.Carried) return false;
            Vector3 aside = hips.position - from, way = v;
            float high = aside.y;
            aside.y = way.y = 0f;
            var r = new Rider
            {
                carry = carry, legs = legs, hips = hips, body = hips.GetComponent<Rigidbody>(), from = from, velocity = v, aside = aside, high = high,
                facing = way.sqrMagnitude > .01f ? way.normalized : space.forward, seconds = SecondsFor(space.InverseTransformPoint(from)),
            };
            if (!Take(r)) return false;
            riders.Add(r);
            return true;
        }

        void CarryOn(float dt)
        {
            for (int i = riders.Count - 1; i >= 0; i--)
            {
                var r = riders[i];
                r.t += dt;
                // Gone, or somewhere else altogether (put back on a checkpoint, taken by something else): no longer the steam's.
                float off = r.hips != null ? (HipsOf(r) - r.hips.position).magnitude : 0f;
                bool lost = r.hips == null || off > LostAt;
                // (held up by something and let go: at the arc's own speed, not at that of the pull back onto it, 30 m/s)
                if (lost && r.hips != null) r.carry.Drop(off < 2f * LostAt ? r.velocity + Physics.gravity * r.t : Vector3.down * .5f);
                if (!lost && r.t >= r.seconds)
                {
                    // At the floor: let go with what it has left, and leave the landing to its physics.
                    r.carry.Drop(VelocityOf(r, r.seconds));
                    var soft = r.carry as ISoftLanding;
                    soft?.LandSoft(SoftFor, SoftStiffness);
                    soft?.Reel(r.facing, ReelFor, ReelDegrees);
                    r.legs?.HoldStill(HoldOnLanding);
                    riders.RemoveAt(i);
                    continue;
                }
                if (lost || !Take(r)) riders.RemoveAt(i);
            }
        }

        // How far along the floor it is `t` s after the throw, and how fast (`speed`): a little over the arc's own speed, so
        // that easing off over the last Brake s still ends on the landing, at LandSpeed. Its height is the arc's.
        static Vector3 Along(Rider r, float t, out Vector3 speed)
        {
            Vector3 way = r.velocity;
            way.y = 0f;
            float v = way.magnitude, all = r.seconds;
            way = v > .01f ? way / v : Vector3.zero;
            float brake = Mathf.Min(Brake, all * .5f), last = Mathf.Min(LandSpeed, v);
            float cruise = (v * all - last * brake * .5f) / (all - brake * .5f), over = t - (all - brake);
            if (over <= 0f) { speed = way * cruise; return way * (cruise * t); }
            speed = way * (cruise - (cruise - last) * over / brake);
            return way * (cruise * t - (cruise - last) * over * over / (2f * brake));
        }

        static Vector3 VelocityOf(Rider r, float t)
        {
            Along(r, t, out Vector3 speed);
            return speed + Vector3.up * (r.velocity.y + Physics.gravity.y * t);
        }

        // Where its hips are now: over the feet on the way, from as high as they were to a standing pawn's.
        static Vector3 HipsOf(Rider r)
        {
            float on = Mathf.Clamp01(r.t / Settle), t = Mathf.Min(r.t, r.seconds);
            return r.from + Along(r, t, out _) + Vector3.up * (r.velocity.y * t + .5f * Physics.gravity.y * t * t)
                   + r.aside * (1f - on) + Vector3.up * Mathf.Lerp(r.high, StandHips + Clear, on);
        }

        // Leaning into it on the way up, nearly upright again (TouchLean) well before the floor.
        static bool Take(Rider r)
        {
            float k = r.seconds > 0f ? Mathf.Clamp01(r.t / r.seconds) : 1f;
            float lean = FlightLean * Mathf.Clamp01(k / .12f) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.45f, .8f, k)));
            lean = Mathf.Max(lean, TouchLean * Mathf.Clamp01(k / .12f));
            return r.carry.Carry(HipsOf(r), VelocityOf(r, Mathf.Min(r.t, r.seconds)), r.facing, lean);
        }
    }

    // ③ ⑤ ⑦ Where a throw goes, without a word (v0.4, 12-28): small gold balls run along its arc from the circle to the gold
    // ring, over and over - a picture, a pure function of the clock.
    public sealed class ThrowGuide : MonoBehaviour, IAlchemyPicture
    {
        public const float Lap = 2.4f, Size = .24f, Over = .9f;   // s a ball takes for the whole arc; m across; m over the feet's arc

        [SerializeField] Transform[] balls = new Transform[0];
        [SerializeField] Vector3 from, velocity;
        [SerializeField] float seconds;

        public void Configure(Transform[] all, Vector3 start, Vector3 throwAt, float inTheAir)
        {
            balls = all; from = start; velocity = throwAt; seconds = inTheAir;
        }

        void Update() => PosePicture(ObstacleClock.Now);

        public void PosePicture(double time)
        {
            for (int i = 0; i < balls.Length; i++)
            {
                if (balls[i] == null) continue;
                float k = (float)RoyalAlchemyLabTimes.Mod(time / Lap + (double)i / balls.Length, 1.0), t = k * seconds;
                balls[i].localPosition = from + velocity * t + Physics.gravity * (.5f * t * t) + Vector3.up * Over;
                balls[i].localScale = Vector3.one * (Size * Mathf.Clamp01(Mathf.Min(k, 1f - k) / .08f));
            }
        }
    }

    // The light on a landing ring: there to be seen from the other floor, in the way of the eye on its own. It goes out as the
    // camera comes near (whoever has come down on the lid sees the lid's circles).
    public sealed class LandingLight : MonoBehaviour
    {
        public const float Out = 7f, Full = 10f;   // m from the camera

        Renderer look;
        MaterialPropertyBlock block;
        Color colour;
        float shown = 1f;

        void LateUpdate()
        {
            var eye = Camera.main;
            if (eye != null) SeenFrom(eye.transform.position);
        }

        public void SeenFrom(Vector3 eye)
        {
            if (look == null)
            {
                look = GetComponent<Renderer>();
                if (look == null) return;
                block = new MaterialPropertyBlock();
                colour = look.sharedMaterial.color;
            }
            float k = Mathf.InverseLerp(Out, Full, Vector3.Distance(eye, transform.position));
            if (Mathf.Abs(k - shown) < .004f && k != 0f && k != 1f || k == shown) return;
            shown = k;
            look.enabled = k > 0f;
            ChessFight.Game.LitMaterials.SetColor(block, new Color(colour.r, colour.g, colour.b, colour.a * k));
            look.SetPropertyBlock(block);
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
    // climbs the face every PumpCycle s and strikes whoever it touches (IHitReceiver.ApplyHit with `drop`, the only hit a
    // hanging pawn takes): a climber drops to the landing at the foot, one who leans on the foot of it is knocked back.
    // 12-30 (the user, with a picture of the slug on the coil: "연금술실 판정 넣어주고 콜라이더에 맞게"): what it touches with is
    // what is drawn - a roll as wide, as high and as far out of the face as AlchemyMolten.shader's - against the pawn's own
    // colliders, any of them. Before, only the hands counted, and in truth nobody's: a hanging pawn is kinematic, which
    // ImportedObstacleActor.AddObstacleHit turns away (ShakeOff does not). The way up is right behind one: the next leaves the foot PumpCycle s after it.
    public sealed class CoolingWorm : MonoBehaviour, IAlchemyPicture
    {
        // The slug as RoyalAlchemyLabDressing.Devices.cs's MetalMesh draws it: a roll SlugR m thick to its skin, its axis SlugOut
        // m out of the face, round at its ends, SlugHalf m from the middle to either tip. Change them together.
        public const float SlugR = .27f, SlugOut = .06f, SlugHalf = (RoyalAlchemyLabBuilder.WormW - .2f) * .5f;
        // m/s a struck pawn is thrown out of the face and down, s it is down.
        const float KnockOut = 2.2f, KnockDown = .5f, DownFor = .5f;

        [SerializeField] Transform space, slug, beam;
        [SerializeField] Vector3 foot, outward;
        [SerializeField] float width = 2.4f;

        static readonly Collider[] found = new Collider[256];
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
            // Everyone any of whose colliders is in the roll, once a slug.
            Ends(h, out Vector3 a, out Vector3 b);
            int n = Physics.OverlapCapsuleNonAlloc(space.TransformPoint(a), space.TransformPoint(b), SlugR, found, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var actor = ImportedObstacleActor.Find(found[i]);
                if (actor == null || !actor.CanBeShakenOff || !shaken.Add(actor)) continue;
                actor.ShakeOff(space.TransformDirection(outward * KnockOut + Vector3.down * KnockDown), DownFor);
                Dropped++;
            }
        }

        // The two middles of the roll's round ends (the section's frame) with the slug `h` m over the foot.
        public void Ends(float h, out Vector3 a, out Vector3 b)
        {
            Vector3 middle = foot + Vector3.up * h + outward * SlugOut, side = Vector3.Cross(Vector3.up, outward) * (SlugHalf - SlugR);
            a = middle - side;
            b = middle + side;
        }

        // (the Scene view: what it touches with)
        void OnDrawGizmosSelected()
        {
            float h = RoyalAlchemyLabTimes.Slug(ObstacleClock.Now);
            if (space == null || float.IsNaN(h)) return;
            Ends(h, out Vector3 a, out Vector3 b);
            Gizmos.color = new Color(1f, .5f, .1f);
            Gizmos.DrawWireSphere(space.TransformPoint(a), SlugR);
            Gizmos.DrawWireSphere(space.TransformPoint(b), SlugR);
            foreach (var up in new[] { Vector3.up, Vector3.down, outward, -outward })
                Gizmos.DrawLine(space.TransformPoint(a + up * SlugR), space.TransformPoint(b + up * SlugR));
        }
    }

    // ------------------------------------------------------------------ ⑤ a pot still

    // A copper pot by the east athanor's ring walk: it boils over every PotCycle s and its froth throws whoever it touches
    // off the athanor's top (outwards from the athanor); the lid rattles first. The froth is a picture: FoamTouches is its
    // shape.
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
                float jig = rattle ? Mathf.Abs(Mathf.Sin((float)RoyalAlchemyLabTimes.PotPhase(pot, time) * 40f)) * .18f : 0f;
                lid.localPosition = new Vector3(lid.localPosition.x, jig, lid.localPosition.z);
            }
            if (foam != null)
            {
                bool on = RoyalAlchemyLabTimes.Foaming(pot, time);
                if (foam.gameObject.activeSelf != on) foam.gameObject.SetActive(on);
                if (on)
                {
                    float k = Mathf.Clamp01((float)(RoyalAlchemyLabTimes.PotPhase(pot, time) / .3));
                    // (the grey box's: drawn out towards the rim as it throws, FoamStretch)
                    Vector3 outward = centre - towerCentre;
                    outward.y = 0f;
                    outward.Normalize();
                    foam.localPosition = centre + Vector3.up * .6f + outward * (.5f * k);
                    foam.localRotation = Quaternion.LookRotation(outward, Vector3.up);
                    foam.localScale = new Vector3(RoyalAlchemyLabTimes.FoamReach * 2f * k, .5f + .6f * k, (RoyalAlchemyLabTimes.FoamReach * 2f + 1f) * k);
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
            float since = (float)RoyalAlchemyLabTimes.PotPhase(pot, now);
            int n = Physics.OverlapSphereNonAlloc(c + Vector3.up * 1f, RoyalAlchemyLabTimes.FoamReach * 1.6f + 1f, found, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var actor = ImportedObstacleActor.Find(found[i]);
                if (actor == null || !actor.CanReceiveObstacle || thrown.Contains(actor)) continue;
                var at = space.InverseTransformPoint(actor.Position);
                // (at: the feet)
                float stretch = RoyalAlchemyLabTimes.FoamStretch(at.x - centre.x, at.z - centre.z, centre.x - towerCentre.x, centre.z - towerCentre.z, RoyalAlchemyLabBuilder.TowerR);
                if (at.y < top - .5f || !RoyalAlchemyLabTimes.FoamTouches(new Vector2(at.x - centre.x, at.z - centre.z).magnitude, at.y - top, since, stretch)) continue;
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
            if (lid != null) lid.localPosition = new Vector3(lid.localPosition.x, tell ? Mathf.Abs(Mathf.Sin((float)RoyalAlchemyLabTimes.Mod(time, RoyalAlchemyLabTimes.LidCycle) * 30f)) * .35f : 0f, lid.localPosition.z);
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

    // ------------------------------------------------------------------ ⑦ the exit's spout

    // The beak pipe's mouth over the exit's gold ring blows down on it every Pulse s (RoyalAlchemyLabTimes.SpoutFull: seven charges
    // of ten full, three spent at the helmet's valve before they get there), just after the tank lid's throw has come down. A full
    // one drops whoever is under it onto the floor where they are - their run stopped, pressed down, nothing sideways (12-29,
    // the user: "플레이어가 바닥으로 떨어져야 한다") - so it costs a fall and getting up. Its charges are seen on their way (`pulses` along `way`:
    // up the still's neck, down the pipe), the small ones are the spent ones.
    public sealed class SpoutBlast : MonoBehaviour, IAlchemyPicture
    {
        public const float Radius = 1.9f, High = 1.6f;           // m round the ring's middle; feet higher over the floor than that are not reached
        public const float Slam = 3f;                            // m/s it presses them down with
        public const float Down = 1f;                            // s

        [SerializeField] Transform space, column;
        [SerializeField] Transform[] pulses;
        [SerializeField] Vector3 centre;                         // on the floor (section frame)
        [SerializeField] Vector3[] way;                          // the neck's foot, the helmet, on along the pipe to the mouth
        [SerializeField] SteamJump[] throwers;                   // whom these still carry is not down yet

        static readonly Collider[] found = new Collider[256];
        readonly HashSet<ImportedObstacleActor> hit = new HashSet<ImportedObstacleActor>();
        long hitBy = long.MinValue;
        public int Hits { get; private set; }
        public Vector3 Centre => centre;
        public bool Off { get; set; }                            // the validation's: where the throws come down with nothing in the way
        public event Action<SpoutBlast, ICharacterDriver> Struck;

        public void Configure(Transform frame, Vector3 floor, Vector3[] path, Transform jet, Transform[] charges, SteamJump[] jumps)
        {
            space = frame; centre = floor; way = path; column = jet; pulses = charges; throwers = jumps;
        }

        // Where a charge is `before` s before it is out: up the neck at one speed, along the pipe at another.
        public Vector3 On(double before)
        {
            if (before >= RoyalAlchemyLabTimes.SpoutPipe)
                return Vector3.Lerp(way[1], way[0], (float)((before - RoyalAlchemyLabTimes.SpoutPipe) / (RoyalAlchemyLabTimes.SpoutClimb - RoyalAlchemyLabTimes.SpoutPipe)));
            float all = 0f;
            for (int i = 2; i < way.Length; i++) all += Vector3.Distance(way[i - 1], way[i]);
            float to = all * (1f - (float)(before / RoyalAlchemyLabTimes.SpoutPipe));
            for (int i = 2; i < way.Length; i++)
            {
                float d = Vector3.Distance(way[i - 1], way[i]);
                if (to <= d) return Vector3.Lerp(way[i - 1], way[i], to / d);
                to -= d;
            }
            return way[way.Length - 1];
        }

        void Update() => PosePicture(ObstacleClock.Now);

        public void PosePicture(double time)
        {
            long now = RoyalAlchemyLabTimes.Spout(time);
            double since = RoyalAlchemyLabTimes.SinceFire(RoyalAlchemyLabTimes.Pulse, RoyalAlchemyLabTimes.SpoutPhase, time);
            if (column != null)
            {
                bool on = since < RoyalAlchemyLabTimes.SpoutOn;
                if (column.gameObject.activeSelf != on) column.gameObject.SetActive(on);
                float wide = RoyalAlchemyLabTimes.SpoutFull(now) ? 1f : .22f, k = Mathf.Clamp01((float)(since / .12)) * Mathf.Clamp01((float)((RoyalAlchemyLabTimes.SpoutOn - since) / .2));
                column.localScale = new Vector3(wide * k, 1f, wide * k);
            }
            for (int i = 0; pulses != null && i < pulses.Length; i++)
            {
                double before = RoyalAlchemyLabTimes.Pulse * (i + 1) - since;
                bool on = before <= RoyalAlchemyLabTimes.SpoutClimb;
                if (pulses[i].gameObject.activeSelf != on) pulses[i].gameObject.SetActive(on);
                if (!on) continue;
                pulses[i].localPosition = On(before);
                bool full = before > RoyalAlchemyLabTimes.SpoutPipe || RoyalAlchemyLabTimes.SpoutFull(now + 1 + i);
                pulses[i].localScale = Vector3.one * (full ? 1f : .45f);
            }
        }

        void FixedUpdate()
        {
            double now = ObstacleClock.Now;
            if (Off || !ObstacleClock.Authority || space == null) return;
            if (RoyalAlchemyLabTimes.SinceFire(RoyalAlchemyLabTimes.Pulse, RoyalAlchemyLabTimes.SpoutPhase, now) >= RoyalAlchemyLabTimes.SpoutOn) return;
            long index = RoyalAlchemyLabTimes.Spout(now);
            if (!RoyalAlchemyLabTimes.SpoutFull(index)) return;
            if (index != hitBy) { hit.Clear(); hitBy = index; }
            int n = Physics.OverlapSphereNonAlloc(space.TransformPoint(centre + Vector3.up), Radius + 1f, found, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var actor = ImportedObstacleActor.Find(found[i]);
                if (actor == null || !actor.CanReceiveObstacle || hit.Contains(actor)) continue;
                var at = space.InverseTransformPoint(actor.Position) - centre;
                if (new Vector2(at.x, at.z).magnitude > Radius || at.y < -.4f || at.y > High) continue;
                var driver = found[i].GetComponentInParent<ICharacterDriver>();
                if (throwers != null && Array.Exists(throwers, j => j != null && j.Carries(driver.FollowTarget))) continue;
                hit.Add(actor);
                // (all its speed over the floor is taken from it, the skid it landed with too: it falls where it is)
                Vector3 run = actor.Velocity;
                run.y = 0f;
                actor.AddObstacleHit(-run + Vector3.down * Slam, Down);
                Hits++;
                Struck?.Invoke(this, driver);
            }
        }
    }
}
