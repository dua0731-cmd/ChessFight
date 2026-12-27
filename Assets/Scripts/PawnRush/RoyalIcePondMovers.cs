using System;
using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;
using T = ChessFight.PawnRush.RoyalIcePondTimes;

namespace ChessFight.PawnRush
{
    // The royal ice pond's machines (왕실 얼음 연못, R1120 design v0.1 ① - ⑤ and ⑦; ⑥ the ice house's avalanche is in
    // RoyalIcePondSlide.cs). Every machine here runs on the shared obstacle clock - the same on every PC, no bytes online -
    // and every number is royal_ice_pond_layout.py's (ArtSource/PawnRush/RoyalIcePond), copied here when the grey box was
    // built; from now on these are the ones that count. Heights are the design's: the ice at 0, the bank at 4.4 (the builder
    // puts its frame 4.4 m under the section's, so the entry's threshold is the section's origin). What a machine does to a
    // pawn (a drop off a wall, a slip, a push down the glaze) is done only on the PC that simulates the characters
    // (ObstacleClock.Authority). Clock times are doubles reduced by each machine's period first (the match clock is the
    // Unix time: PITFALLS 11).
    public static class RoyalIcePondTimes
    {
        public static double Mod(double a, double n) { double r = a % n; return r < 0.0 ? r + n : r; }
        public static float Ease(float k) { k = Mathf.Clamp01(k); return k * k * (3f - 2f * k); }

        // ------------------------------------------------------------------ the pond (angles: 0 east, 90 north)
        public static readonly Vector2 C = new Vector2(0f, 64f);
        public const float RRim = 54f, RBank = 43f, RIceOut = 35f, RIceIn = 20f, RMoat = 11.5f, RPav = 5f;
        public const float BankY = 4.4f, HillY = 6.6f, EaveY = 3f, RoofTop = 4.1f, CrownY = 5.2f, VaultY = 6.6f, DeckY = 8.8f, TowerTop = 15f;
        public const float WaterY = -.3f, IceThick = .6f;
        public const float BandA0 = 90f, BandA1 = 272f, RRun = 24f, BankRun = 46.5f;

        public static Vector3 P(float r, float deg, float y = 0f)
        {
            float a = deg * Mathf.Deg2Rad;
            return new Vector3(C.x + r * Mathf.Cos(a), y, C.y + r * Mathf.Sin(a));
        }

        public static float Radius(Vector3 p) => new Vector2(p.x - C.x, p.z - C.y).magnitude;
        public static float Angle(Vector3 p) => (float)Mod(Mathf.Atan2(p.z - C.y, p.x - C.x) * Mathf.Rad2Deg, 360.0);

        // A direction along the ground at `deg` (0 east, 90 north).
        public static Vector3 Dir(float deg) => new Vector3(Mathf.Cos(deg * Mathf.Deg2Rad), 0f, Mathf.Sin(deg * Mathf.Deg2Rad));

        // ------------------------------------------------------------------ ① the sled hill: the players go down the chute
        // themselves (R1120 grey box, the user 12-20: "썰매는 하지 않는다 플레이어가 직접 내려가게 함" - the sleds are gone).
        public static readonly Vector3 Gate = new Vector3(0f, HillY, 17.5f), ChuteFoot = new Vector3(-1.6f, 0f, 31f);
        public static readonly Vector3 Land = P(RRun, 258f);

        // ------------------------------------------------------------------ ② the ice saws: the strip behind a saw opens
        public static readonly float[] Rails = { 240f, 214f };
        public const float RailLen = RIceOut - RIceIn, SawV = 3f, SawPause = 1.5f, SawOpen = 4f, Strip = 2f, SawCycle = 2f * (RailLen / SawV + SawPause);
        public static readonly float[] SawShift = { 0f, 6.5f };
        public const float CrossS = RRun - RIceIn, OpenDelay = .3f, OpenTilt = 22f, OpenSink = .9f;
        public const int StripSegments = 15;   // 1 m each along a rail

        public static float SawAt(double t, int i)
        {
            float u = (float)Mod(t - SawShift[i], SawCycle), run = RailLen / SawV;
            if (u < SawPause) return 0f;
            if (u < SawPause + run) return SawV * (u - SawPause);
            if (u < 2f * SawPause + run) return RailLen;
            return RailLen - SawV * (u - 2f * SawPause - run);
        }

        // How hard saw i cuts (0 standing at an end, 1 under way): pictures.
        public static float SawCutting(double t, int i)
        {
            float u = (float)Mod(t - SawShift[i], SawCycle), run = RailLen / SawV;
            float into = u < 2f * SawPause + run ? u - SawPause : u - 2f * SawPause - run;
            return Mathf.Clamp01(Mathf.Min(into, run - into) / .2f);
        }

        // How far open the strip is at `s` (0 shut, 1 tilted open in the water): it opens just behind the cart, lies open
        // until SawOpen after the cart passed and floats back. 12-25: open from either of its last two passes - near the
        // rail's ends the cart is back before the first one's time is up, and counting the last alone snapped the slab shut
        // under it for OpenDelay (0.9 m in a step).
        public static float StripOpen(double t, int i, float s)
        {
            float u = (float)Mod(t - SawShift[i], SawCycle), run = RailLen / SawV;
            return Mathf.Max(OpenAfter((float)Mod(u - (SawPause + s / SawV), SawCycle)), OpenAfter((float)Mod(u - (2f * SawPause + run + (RailLen - s) / SawV), SawCycle)));
        }

        static float OpenAfter(float since)
        {
            if (since < OpenDelay || since >= SawOpen) return 0f;
            if (since < OpenDelay + .25f) return Ease((since - OpenDelay) / .25f);
            if (since > SawOpen - .6f) return Ease((SawOpen - since) / .6f);
            return 1f;
        }

        public static Vector3 RailPoint(int i, float s, float y = 0f) => P(RIceIn + s, Rails[i], y);

        // ------------------------------------------------------------------ ③ the skating carousel (the west windmill turns it)
        public static readonly Vector2 K = new Vector2(-27.5f, 64f);
        public const float LaneZ0 = 58.5f, LaneZ1 = 69.5f;
        public const int Arms = 6;
        public const float RArm = 7f, Turn = 10f, HandleY = 1.3f, GrabAt = 300f, HubR = 1f, ArmY = 2.8f, HandleL = 1.2f, HandleD = .12f;
        // Where a handle is at GrabAt: on the lane's south edge where the band's way arrives (R1120 grey box: 270° put the
        // grab spot 4 m back west of the way's end, facing away from the skating yard).
        public static readonly Vector3 Grab = new Vector3(K.x + RArm * Mathf.Cos(GrabAt * Mathf.Deg2Rad), 0f, K.y + RArm * Mathf.Sin(GrabAt * Mathf.Deg2Rad));
        public static readonly Vector3 Windmill = P(48.5f, 180f, BankY);

        public static float ArmAngle(double t, int j) => (float)Mod(GrabAt - 360.0 * Mod(t, Turn) / Turn + 360.0 / Arms * j, 360.0);
        public static float CarouselYaw(double t) => (float)Mod(360.0 * Mod(t, Turn) / Turn - GrabAt, 360.0);
        public static Vector3 Handle(double t, int j) =>
            new Vector3(K.x + RArm * Mathf.Cos(ArmAngle(t, j) * Mathf.Deg2Rad), HandleY, K.y + RArm * Mathf.Sin(ArmAngle(t, j) * Mathf.Deg2Rad));

        // ------------------------------------------------------------------ ④ the floes and the eave's snow sweep
        // R1120 user 12-20 "여기 레벨을 좀 올려": floes 2 -> 1.6 m, rings .5 -> .8 m/s, tip 14 -> 20 deg, snow every 8 -> 6 s.
        public const float JettyA = 95f, JettyW = 4f, Floe = 1.6f, FloeThick = .4f, TiltMax = 20f, TiltEase = .6f;
        public static readonly float[] RingR = { 10f, 7f };
        public static readonly int[] RingN = { 10, 7 };
        public static readonly float[] RingV = { -.8f, .8f };   // m/s, - = clockwise
        // R1120 user 12-22 "빙판에 착지 하면 빙판이 살짝 가라앉음": how far a floe sits down under one pawn and each one more, the
        // most it ever goes (its top stays over the water), its bob (s) and how fast that dies, a landing's push.
        public const float FloeDip = .045f, FloeDipMore = .02f, FloeDipMost = .13f, FloeBob = .9f, FloeBobDamping = .32f, LandPush = .075f, LandPushMost = .5f;
        public const float SnowR = 3.8f, SnowTurn = 6f, SnowFall = .4f, SnowSpan = 360f / SnowTurn * SnowFall;
        // R1120 user 12-21 "가운데를 더 높게 만들어줘서 움직이는 재설차랑 레이어를 확실히 구분": inside the cart's lane the roof
        // rises to a crown (a steeper cone from PavCrownR up to PavCrownTop); the lane and its rail keep the 12° cone.
        public const float PavCrownR = 3f, PavCrownTop = 5.1f;
        public static float PavCrownBase => RoofTop - (RoofTop - EaveY) * PavCrownR / RPav;
        public static float PavRoofY(float r) => r >= PavCrownR ? RoofTop - (RoofTop - EaveY) * r / RPav
                                                                : PavCrownTop - (PavCrownTop - PavCrownBase) * r / PavCrownR;

        public static float FloeAngle(double t, int ring, int k) =>
            (float)Mod(360.0 / RingN[ring] * k + Mod(RingV[ring] / RingR[ring] * Mathf.Rad2Deg * t, 360.0), 360.0);

        public static float SnowAngle(double t) => (float)Mod(-360.0 * Mod(t, SnowTurn) / SnowTurn, 360.0);

        // The snow the cart pushes over the eave falls for SnowFall at each spot: behind the cart (it goes clockwise).
        public static bool SnowFalling(double t, float deg) => Mod(deg - SnowAngle(t), 360.0) < SnowSpan;

        // 12-26, the user on a picture of a pawn standing on the roof beside the cart, in its snow: "여기 있어도 똑같이 판정 되게
        // 해줘". On the roof that snow is a band from before the plough to a little behind the cart's middle (degrees of its
        // round), from the lane out over the eave (measured off the grains IP_Snow.compute draws). Inside RoofSnowR0 one
        // stands clear of it: the crown, and checkpoint 6's spots (the furthest is 3.13 m out).
        public const float RoofSnowAhead = 16f, RoofSnowBehind = 12f, RoofSnowR0 = 3.4f, RoofSnowR1 = RPav + .6f, RoofSnowDeep = .95f;
        public static bool SnowOnRoof(double t, float deg) => Mod(deg - SnowAngle(t) + RoofSnowAhead, 360.0) < RoofSnowAhead + RoofSnowBehind;

        // ------------------------------------------------------------------ ⑤ the glazed bridge (the sprinkler and the sand cart)
        public const float BridgeA = 14f, BridgeW = 4f, GlazeR0 = 14f, GlazeR1 = 22f, GlazeY0 = 3.8f;
        public const float GlazeSlip = .3f;
        // 12-22, the user: "이 부분은 시간 타이밍 판정을 바꿔도 되니 극한의 효율로 연출을 해봐" - before: every 10 s, 4 s of ice, both at 8 m/s,
        // one push of 2.5 m/s all over it. Now a wave comes down first (GlazeWave m deep, it shoves; jumped over it does nothing),
        // the ice behind it pushes less, the sand breaks it off: at any spot 3.6 s slippery, 5.4 s safe (3 : 2 as before).
        public const float GlazeCycle = 9f, GlazeHold = 3.6f, SheetV = 6f, SandV = 6f, GlazePush = 2.2f, GlazeWave = .9f, WavePush = 5f, WaveTop = .42f;
        public const float CartWait = .4f, CartBack = 2.6f, CartWarn = .8f;
        // The user, 12-25: "얼음은 오른쪽 모래는 왼쪽에 배치해주고": a track beside each edge of the deck, the sprinkler's on the right of
        // whoever climbs (+x), the sand cart's on the left.
        public const float CartRail = BridgeW * .5f + .55f;
        public static readonly Vector2[] Bridge = { new Vector2(RPav, EaveY), new Vector2(GlazeR0, GlazeY0), new Vector2(GlazeR1, CrownY), new Vector2(RBank + .5f, BankY) };
        public static float GlazeLen => GlazeR1 - GlazeR0;

        // d = metres below the crown along the bridge (0 .. 8): the water sheet runs down from the crown at SheetV each
        // cycle; the sand cart leaves the crown GlazeHold later and runs down at SandV.
        public static bool Glazed(double t, float d)
        {
            double u = Mod(t, GlazeCycle);
            foreach (double k in new[] { 0.0, -GlazeCycle })
                if (d / SheetV <= u - k && u - k < GlazeHold + d / SandV) return true;
            return false;
        }

        public static float SprayAt(double t) { double u = Mod(t, GlazeCycle); return u < GlazeLen / SheetV ? (float)(u * SheetV) : -1f; }
        public static float SandAt(double t) { double u = Mod(t, GlazeCycle) - GlazeHold; return u >= 0.0 && u < GlazeLen / SandV ? (float)(u * SandV) : -1f; }

        // The wave's own shove: its first GlazeWave metres.
        public static bool GlazeWaveAt(double t, float d)
        {
            double m = Mod(t, GlazeCycle) * SheetV - d;
            return m >= 0.0 && m < GlazeWave;
        }

        // Where a cart stands on its rail, metres below the crown, `u` seconds after it set off: down, a rest, wound up again.
        public static float CartAt(double u, float speed)
        {
            double run = GlazeLen / speed;
            if (u < run) return (float)(u * speed);
            float back = Ease((float)((u - run - CartWait) / CartBack));
            return GlazeLen * (1f - back);
        }

        // What the two carts do with themselves, `u` seconds after they set off (pictures). The sprinkler's flap (degrees up from
        // hanging shut): it rattles while the cart shudders, is knocked open as the ice water comes, falls shut after it.
        public static float FlapAt(double u)
        {
            float run = GlazeLen / SheetV + .12f, s = (float)u;
            if (s < run) return 100f * (1f - Mathf.Exp(-17f * s) * Mathf.Cos(26f * s));
            s -= run;
            if (s < .24f) return 100f * (1f - s * s / (.24f * .24f));
            if (s < 1.4f) return 16f * Mathf.Exp(-5f * (s - .24f)) * Mathf.Abs(Mathf.Sin(13f * (s - .24f)));
            return 13f * CartReady(u) * Mathf.Abs(Mathf.Sin((float)(u * 31.0)));
        }

        // The sand hopper's tip towards the deck (degrees), its gate (degrees open) and how much of its load is out (0 - 1).
        public static float HopperAt(double u)
        {
            float run = GlazeLen / SandV, s = (float)u;
            if (s < run + .15f) return 5f + 21f * Ease(s / .22f) + 1.2f * Mathf.Sin(44f * s) * Mathf.Clamp01(s / .2f);
            if (s < run + 1.5f) return 26f * (1f - Ease((s - run - .15f) / 1.35f));
            return 5f * Ease(CartReady(u));
        }

        public static float GateAt(double u)
        {
            float run = GlazeLen / SandV, s = (float)u;
            if (s < run + .1f) return 5f + 33f * Ease(s / .1f);
            if (s < run + .3f) return 38f * (1f - Ease((s - run - .1f) / .2f));
            return 5f * CartReady(u);
        }

        public static float LoadOut(double u)
        {
            float run = GlazeLen / SandV, s = (float)u;
            return s < run ? s / run : 1f - Ease((s - run - CartWait - CartBack * .4f) / 3f);
        }

        // The spreading disc under the chute: up to speed while the cart shudders, a run down after; seven turns in all, so that
        // the next cycle begins where this one ends.
        public static float DiscAt(double u)
        {
            const float slow = 1f, turns = 7f * 360f;
            float run = GlazeLen / SandV, s = (float)Mod(u + CartWarn, GlazeCycle), rest = (float)GlazeCycle - CartWarn - run;
            float speed = turns / (CartWarn * .5f + run + slow * (1f - Mathf.Exp(-rest / slow)));
            if (s < CartWarn) return speed * .5f * s * s / CartWarn;
            if (s < CartWarn + run) return speed * (s - CartWarn * .5f);
            return speed * (CartWarn * .5f + run + slow * (1f - Mathf.Exp(-(s - CartWarn - run) / slow)));
        }

        // 0 - 1 in the last CartWarn seconds before a cart sets off (it shudders on its brake).
        public static float CartReady(double u) => Mathf.Clamp01(1f - (float)(GlazeCycle - u) / CartWarn);

        // The bridge's deck height `r` metres out from the pavilion's middle.
        public static float BridgeY(float r)
        {
            for (int i = 1; i < Bridge.Length; i++)
                if (r <= Bridge[i].x) return Mathf.Lerp(Bridge[i - 1].y, Bridge[i].y, Mathf.InverseLerp(Bridge[i - 1].x, Bridge[i].x, r));
            return Bridge[Bridge.Length - 1].y;
        }

        // ------------------------------------------------------------------ ⑥ the ice house (numbers here; the avalanche in RoyalIcePondSlide)
        public const float VaultMid = 44f, MatD = 2.6f, RibD = .8f, Pitch = MatD + RibD, Field = Rows * Pitch + RibD;
        public const int Rows = 5;
        public const float StripR0 = 43f, StripR1 = 50f, RoofThick = .25f, TankY = 2.6f, TankFloorY = .4f;
        public static float Deg(float metres) => metres / BankRun * Mathf.Rad2Deg;
        public static float VaultA0 => VaultMid - Deg(Field * .5f);
        public static float VaultA1 => VaultMid + Deg(Field * .5f);
        public static float StairDeg => Deg(3f);
        public static float RibA(int k) => VaultA0 + Deg(k * Pitch);
        public static float RowA(int row) => VaultA0 + Deg(RibD + row * Pitch);

        // R1120 12-22, the user: "마지막 건초 떨어지는 장애물 빼주고 산사태 느낌이나게 입자로 진행해줘" - the straw mats over the hatches are
        // gone and the roof is whole; the snow of the drift behind it comes down over it into the pond instead, in two lanes by
        // turns. Between them the roof stays clear (SlideS1[0] .. SlideS0[1]): one can wait there. s: metres along the roof from
        // its south-east end (at r BankRun). Seconds since a lane let go -> where its snow is; IP_SlideCommon.hlsl has the same.
        public static readonly float[] SlideS0 = { .3f, 10.3f }, SlideS1 = { 7.5f, 17.5f }, SlideShift = { 0f, 4f };
        public const float SlideCycle = 8f, SlidePull = 7.5f, SlideSpeed = 8.5f, SlideToe0 = 50.2f, SlideTail0 = 54.8f, SlideLag = .25f,
                           SlideWarn = 1.3f, SlideOver = 2.6f, SlideFall = 1.19f;

        public static float SlideSince(double t, int lane) => (float)Mod(t - SlideShift[lane], SlideCycle);

        public static float SlideRun(float u)
        {
            u = Mathf.Max(0f, u);
            const float full = SlideSpeed / SlidePull;
            return u < full ? .5f * SlidePull * u * u : SlideSpeed * (u - .5f * full);
        }

        public static float SlideGoes(float u) => Mathf.Min(SlidePull * Mathf.Max(0f, u), SlideSpeed);
        public static float SlideToeR(float u) => SlideToe0 - SlideRun(u);
        public static float SlideTailR(float u) => SlideTail0 - SlideRun(u - SlideLag);
        public static float SlideS(Vector3 p) => ((float)Mod(Angle(p) - VaultA0 + 180.0, 360.0) - 180f) * Mathf.Deg2Rad * BankRun;

        // The moving snow is over this place of the roof (or of the drift) now: what carries a pawn off.
        public static bool SlideOverIt(float u, int lane, float s, float r) =>
            u < SlideOver && s > SlideS0[lane] + .1f && s < SlideS1[lane] - .1f && r > StripR0 - .3f && r > SlideToeR(u) + .15f && r < SlideTailR(u) - .9f;

        // ------------------------------------------------------------------ ⑦ the tower lattice
        public const float TowerX0 = -6f, TowerX1 = 6f, TowerZ0 = 110f, TowerZ1 = 122f, LatticeX0 = 2f, LatticeX1 = 5f;
        // The lattice is only climbed (the user 12-20: "탑 격자 그냥 올라가기로" - the lift's carriers are gone).
        public const float LatticeH = DeckY - BankY, ExitZ = 132f;
    }

    // What the builder hangs on a machine that also shows pictures (the validation poses them at a chosen clock time).
    public interface IIcePondPicture
    {
        void PosePicture(double time);
    }

    // Characters an overlap meets, each once, and where their feet are.
    static class IcePondReach
    {
        static readonly Collider[] near = new Collider[1024];
        static readonly List<ICharacterDriver> drivers = new List<ICharacterDriver>();

        public static List<ICharacterDriver> Drivers(Vector3 centre, Vector3 half, Quaternion turn)
        {
            drivers.Clear();
            int n = Physics.OverlapBoxNonAlloc(centre, half, near, turn, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var one = near[i].GetComponentInParent<ICharacterDriver>();
                if (one != null && !drivers.Contains(one)) drivers.Add(one);
            }
            return drivers;
        }

        public static Vector3 Feet(ICharacterDriver driver)
        {
            var launch = (driver as Component)?.GetComponentInParent<ILaunchable>();
            return launch != null ? launch.LaunchFrom : driver.FollowTarget.position;
        }

        public static IHitReceiver Hits(ICharacterDriver driver) => (driver as Component)?.GetComponentInParent<IHitReceiver>();
        public static IFloorSlipReceiver Slips(ICharacterDriver driver) => (driver as Component)?.GetComponentInParent<IFloorSlipReceiver>();
        public static IWindReceiver Wind(ICharacterDriver driver) => (driver as Component)?.GetComponentInParent<IWindReceiver>();
    }

    // R1120 12-26 (the online look-over): on a client every pawn is a network puppet - put pose by pose where the host had it,
    // its bodies kinematic, with no velocity to read - so the pond's water never felt anyone fall in and the splash had one
    // made-up speed. This measures how fast each one goes from where it is drawn. Only where the pawns are not simulated
    // (nothing runs offline or on the host); pictures only. On the splash's object (GardenSplashPool.PuppetSpeed). The royal
    // menagerie's pools and the jewel workshop's water ask it too (R1121, R1123): several may be there, they measure once a frame.
    public sealed class IcePondSpeeds : MonoBehaviour
    {
        const float Window = .03f, TooFast = 40f;      // s between two looks, m/s (more is a respawn, not a motion)

        sealed class Track { public Transform hips; public Vector3 old, mid, now; public float oldAt = -1f, midAt = -1f, nowAt; }

        static readonly Dictionary<ICharacterDriver, Track> tracks = new Dictionary<ICharacterDriver, Track>();
        static readonly List<ICharacterDriver> gone = new List<ICharacterDriver>();

        /// <summary>Off only in the check that shows the water without it.</summary>
        public static bool On = true;

        static float lookAgain;
        static int measured = -1;

        void OnEnable()
        {
            tracks.Clear();
            lookAgain = 0f;
            var pool = GetComponent<GardenSplashPool>();
            if (pool != null) pool.PuppetSpeed = Of;
        }

        void OnDisable()
        {
            tracks.Clear();
            lookAgain = 0f;
        }

        // m/s in the world; zero for one it does not know yet or that was just put somewhere else.
        public static Vector3 Of(ICharacterDriver driver)
        {
            if (!On || driver == null || !tracks.TryGetValue(driver, out var t) || t.oldAt < 0f || t.nowAt - t.oldAt < .01f) return Vector3.zero;
            var v = (t.now - t.old) / (t.nowAt - t.oldAt);
            return v.sqrMagnitude > TooFast * TooFast ? Vector3.zero : v;
        }

        void Update()
        {
            if (ObstacleClock.Authority)
            {
                if (tracks.Count > 0) tracks.Clear();
                lookAgain = 0f;
                return;
            }
            if (measured == Time.frameCount) return;
            measured = Time.frameCount;
            float time = Time.time;
            if (time >= lookAgain)
            {
                lookAgain = time + 1f;
                foreach (var body in FindObjectsByType<Rigidbody>(FindObjectsSortMode.None))
                {
                    var driver = body.GetComponentInParent<ICharacterDriver>();
                    if (driver != null && !tracks.ContainsKey(driver)) tracks[driver] = new Track { hips = driver.FollowTarget };
                }
            }
            gone.Clear();
            foreach (var kv in tracks)
            {
                var t = kv.Value;
                if (t.hips == null) { gone.Add(kv.Key); continue; }
                t.now = t.hips.position;
                t.nowAt = time;
                if (t.midAt >= 0f && time - t.midAt < Window) continue;
                t.old = t.mid; t.oldAt = t.midAt;
                t.mid = t.now; t.midAt = time;
            }
            foreach (var g in gone) tracks.Remove(g);
        }
    }

    // ② A saw cart (this body, built at the frame's origin): it runs out and back along its rail on the clock, its blade
    //    in front; it shoves whoever stands in its way.
    public sealed class IceSawCart : RampartMover
    {
        [SerializeField] int rail;

        public int Rail => rail;

        public void Configure(int i) => rail = i;

        protected override void Local(double time, out Vector3 offset, out Quaternion turn)
        {
            offset = T.RailPoint(rail, T.SawAt(time, rail), .05f);
            turn = Quaternion.LookRotation(T.Dir(T.Rails[rail]), Vector3.up);
        }
    }

    // ② One metre of the strip a saw cuts (this body, built shut in the band, its local z out along the rail): it tilts
    //    open into the water just behind the cart and floats back SawOpen later.
    public sealed class IceSawStrip : RampartMover
    {
        [SerializeField] int rail;
        [SerializeField] float along;   // metres out along the rail (the segment's middle)

        public int Rail => rail;
        public float Along => along;

        public void Configure(int i, float s)
        {
            rail = i;
            along = s;
        }

        public float Open(double time) => T.StripOpen(time, rail, along);

        protected override void Local(double time, out Vector3 offset, out Quaternion turn)
        {
            float f = Open(time);
            offset = new Vector3(0f, -T.OpenSink * f, 0f);
            turn = Quaternion.Euler(0f, 0f, T.OpenTilt * f);
        }
    }

    // ③ The skating carousel: this body (built at the pivot, unturned) turns clockwise on the clock with its hub, arms and
    //    handles (grab only); hanging on a handle carries a pawn (RideWall) and letting go flings it on at the handle's
    //    speed. The windmill's sails on the west bank turn with it (pictures).
    public sealed class SkateCarousel : RampartMover, IIcePondPicture
    {
        [SerializeField] Transform sails;

        public void Configure(Transform windmillSails) => sails = windmillSails;

        protected override void Local(double time, out Vector3 offset, out Quaternion turn)
        {
            offset = Vector3.zero;
            turn = Quaternion.Euler(0f, T.CarouselYaw(time), 0f);
        }

        void LateUpdate() => PosePicture(ObstacleClock.Now);

        public void PosePicture(double time)
        {
            if (sails != null) sails.localRotation = Quaternion.Euler(0f, 0f, (float)T.Mod(time * 24.0, 360.0));
        }
    }

    // ④ A floe (this body, built at the pond's middle, unturned): it goes round its ring on the clock, turned along it.
    //    Two or more standing on it tip it towards them (each PC counts what it sees: nothing is sent).
    //    R1120 12-22: it sits down in the water under whoever is on it, and a landing pushes it down and lets it bob - the
    //    collider with the picture, so the feet stay on it. StateDrivenMover: like the tipping, from the pawns this PC sees and
    //    this PC's own physics steps, never the clock (offline it counts from 0, online it is the Unix time: the same here).
    public sealed class PondFloe : RampartMover
    {
        [SerializeField] int ring, index;

        float tilt;
        Vector3 tiltAxis = Vector3.forward;
        float nextLook, nextFeet;
        float dip, dipV, load;             // m down, m/s down, what the ones on it press it to
        readonly Dictionary<ICharacterDriver, Vector4> feetWere = new Dictionary<ICharacterDriver, Vector4>();   // height over it, down speed, on it, when
        static readonly List<ICharacterDriver> gone = new List<ICharacterDriver>();

        const float FloeTop = .05f;        // the builder's: its top over this body

        public float Dip => dip;
        public float DipSpeed => dipV;
        public int OnIt { get; private set; }
        public int Landings { get; private set; }
        public float LastLanding { get; private set; } = float.NegativeInfinity;   // Time.time

        public int Ring => ring;
        public int Index => index;
        public float Tilt => tilt;
        public int Standing { get; private set; }

        public void Configure(int r, int k)
        {
            ring = r;
            index = k;
        }

        protected override void Local(double time, out Vector3 offset, out Quaternion turn)
        {
            float a = T.FloeAngle(time, ring, index);
            offset = T.Dir(a) * T.RingR[ring] + Vector3.down * dip;
            // Local z along the ring (the way it goes round), x out from the middle.
            turn = Quaternion.LookRotation(new Vector3(-Mathf.Sin(a * Mathf.Deg2Rad), 0f, Mathf.Cos(a * Mathf.Deg2Rad)), Vector3.up)
                 * Quaternion.AngleAxis(tilt, tiltAxis);
        }

        protected override void FixedUpdate()
        {
            if (Time.time >= nextLook)
            {
                nextLook = Time.time + .1f;
                Vector3 centre = transform.position + transform.up * 1f, half = new Vector3(T.Floe * .5f, .9f, T.Floe * .5f);
                Vector3 sum = Vector3.zero;
                Standing = 0;
                foreach (var driver in IcePondReach.Drivers(centre, half, transform.rotation))
                {
                    var local = transform.InverseTransformPoint(IcePondReach.Feet(driver));
                    if (Mathf.Abs(local.x) > T.Floe * .5f + .1f || Mathf.Abs(local.z) > T.Floe * .5f + .1f || local.y < -.3f || local.y > 1.2f) continue;
                    Standing++;
                    sum += local;
                }
                // Tipped about the axis across the line from the middle to the riders (out from the middle if they stand there).
                if (Standing >= 2)
                {
                    Vector2 lean = new Vector2(sum.x, sum.z) / Standing;
                    if (lean.sqrMagnitude < .04f) lean = new Vector2(1f, 0f);
                    tiltAxis = new Vector3(lean.y, 0f, -lean.x).normalized;   // that side goes down
                }
            }
            float want = Standing >= 2 ? T.TiltMax : 0f;
            tilt = Mathf.MoveTowards(tilt, want, T.TiltMax / T.TiltEase * Time.fixedDeltaTime);
            if (Time.time >= nextFeet) Feet();
            const float w = 2f * Mathf.PI / T.FloeBob;
            dipV += (w * w * (load - dip) - 2f * T.FloeBobDamping * w * dipV) * Time.fixedDeltaTime;
            dip += dipV * Time.fixedDeltaTime;
            if (dip > T.FloeDipMost) { dip = T.FloeDipMost; dipV = Mathf.Min(dipV, 0f); }
            else if (dip < -.03f) { dip = -.03f; dipV = Mathf.Max(dipV, 0f); }
            base.FixedUpdate();
        }

        // Who is on it now, and who has just come down on it (how fast: from their feet's height a look before).
        void Feet()
        {
            float time = Time.time;
            nextFeet = time + .035f;
            Vector3 centre = transform.position + transform.up * 1f, half = new Vector3(T.Floe * .5f + .05f, 1.4f, T.Floe * .5f + .05f);
            OnIt = 0;
            foreach (var driver in IcePondReach.Drivers(centre, half, transform.rotation))
            {
                var local = transform.InverseTransformPoint(IcePondReach.Feet(driver));
                if (Mathf.Abs(local.x) > T.Floe * .5f + .15f || Mathf.Abs(local.z) > T.Floe * .5f + .15f) continue;
                bool had = feetWere.TryGetValue(driver, out var was) && time - was.w < .2f;
                float height = local.y - FloeTop, down = had && time > was.w ? (was.x - height) / (time - was.w) : 0f;
                bool wasOn = had && was.z > .5f, on = height > -.35f && height < (wasOn ? .28f : .14f);
                if (on)
                {
                    OnIt++;
                    float fell = Mathf.Max(down, was.y);
                    if (!wasOn && had && fell > .6f)
                    {
                        dipV += Mathf.Min(fell * T.LandPush + .12f, T.LandPushMost);
                        Landings++;
                        LastLanding = time;
                    }
                }
                feetWere[driver] = new Vector4(height, down, on ? 1f : 0f, time);
            }
            load = OnIt == 0 ? 0f : T.FloeDip + T.FloeDipMore * (OnIt - 1);
            if (feetWere.Count == 0) return;
            gone.Clear();
            foreach (var kv in feetWere) if (time - kv.Value.w > 1f) gone.Add(kv.Key);
            foreach (var g in gone) feetWere.Remove(g);
        }
    }

    // ④ The pavilion's roof: the sweep cart on its ring rail goes round on the clock (turned by the finial's wind vane,
    //    which also turns the paddles under the pavilion); the snow it pushes over the eave falls for SnowFall at each spot
    //    and knocks whoever is climbing the wall under it off (once a pass), and since 12-26 whoever stands in it on the roof
    //    the same way. Pictures but for that. This object sits at the pavilion's middle on the ice.
    public sealed class EaveSnow : MonoBehaviour, IIcePondPicture
    {
        [SerializeField] Transform cart, curtain, vane;
        [SerializeField] Transform[] paddles = new Transform[0];

        readonly Dictionary<ICharacterDriver, float> hitAt = new Dictionary<ICharacterDriver, float>();

        // the paddle wheels: degrees a second about their axles (local z, out from the pavilion), eight paddles to PaddleReach
        // (ip_z2_pavilion.py's paddle(): at 0, 45 ... 315 degrees in the wheel's local x-y plane, 0.26 m wide along the axle)
        public const float PaddleTurn = 40f, PaddleReach = .45f, PaddleRoot = .09f, PaddleWidth = .26f;
        public const int PaddleCount = 8;

        public int Knocked { get; private set; }
        public IReadOnlyList<Transform> Paddles => paddles;

        public void Configure(Transform sweepCart, Transform snowCurtain, Transform windVane, Transform[] paddleWheels)
        {
            cart = sweepCart;
            curtain = snowCurtain;
            vane = windVane;
            paddles = paddleWheels;
        }

        void FixedUpdate()
        {
            if (!ObstacleClock.Authority) return;
            double now = ObstacleClock.Now;
            const float low = -.1f, high = T.RoofTop + .5f;
            Vector3 centre = transform.TransformPoint(new Vector3(0f, (low + high) * .5f, 0f));
            foreach (var driver in IcePondReach.Drivers(centre, new Vector3(T.RPav + 1f, (high - low) * .5f, T.RPav + 1f), transform.rotation))
            {
                var feet = transform.InverseTransformPoint(IcePondReach.Feet(driver));
                float r = new Vector2(feet.x, feet.z).magnitude;
                // on the roof (one lying there has its feet under it), or on the wall, not on a floe
                bool roof = feet.y > (r < T.RPav - .2f ? T.PavRoofY(r) - 1f : T.EaveY - .35f);
                if (roof ? r < T.RoofSnowR0 || r > T.RoofSnowR1 || feet.y > T.PavRoofY(r) + T.RoofSnowDeep
                         : r < T.RPav - .2f || r > T.RPav + 1.1f || feet.y < .3f) continue;
                float deg = (float)T.Mod(Mathf.Atan2(feet.z, feet.x) * Mathf.Rad2Deg, 360.0);
                if (!(roof ? T.SnowOnRoof(now, deg) : T.SnowFalling(now, deg))) continue;
                if (hitAt.TryGetValue(driver, out float at) && Time.time - at < 2f) continue;
                var hits = IcePondReach.Hits(driver);
                if (hits == null) continue;
                hitAt[driver] = Time.time;
                // the same 3 m/s: off the wall outwards and down, on the roof along it (pushed into it one stayed lying in the lane)
                hits.ApplyHit(transform.TransformDirection(new Vector3(feet.x, roof ? 0f : -.6f * r, feet.z).normalized * 3f), .4f, 0f, true);
                Knocked++;
                CourseHitSound.Hit(driver as Component, RoyalIcePondSound.HitSnow, transform.TransformPoint(feet + Vector3.up), 1f);   // 12-27: heard on every PC
            }
        }

        void LateUpdate() => PosePicture(ObstacleClock.Now);

        public void PosePicture(double time)
        {
            float a = T.SnowAngle(time);
            Vector3 dir = T.Dir(a);
            if (cart != null)
            {
                cart.localPosition = dir * T.SnowR + Vector3.up * (T.RoofTop - (T.RoofTop - T.EaveY) * T.SnowR / T.RPav + .3f);
                cart.localRotation = Quaternion.LookRotation(new Vector3(dir.z, 0f, -dir.x), Vector3.up);
            }
            if (curtain != null)
            {
                // The falling snow: a sheet down the wall behind the cart, over the span it is falling on.
                float mid = a + T.SnowSpan * .5f;
                curtain.localPosition = T.Dir(mid) * (T.RPav + .35f) + Vector3.up * (T.EaveY * .5f + .2f);
                curtain.localRotation = Quaternion.LookRotation(T.Dir(mid), Vector3.up);
            }
            if (vane != null) vane.localRotation = Quaternion.Euler(0f, -a, 0f);
            foreach (var p in paddles)
                if (p != null) p.localRotation = Quaternion.Euler(0f, 0f, (float)T.Mod(time * PaddleTurn, 360.0));
        }
    }

    // ⑤ The glazed bridge: the sprinkler at the crown sends a water sheet down the 8 m under it every GlazeCycle, the sand
    //    cart follows GlazeHold later. Whoever stands on the glaze is made slippery underfoot (IFloorSlipReceiver: no
    //    look or sound, the user 12-20) and carried down the slope (IWindReceiver, every physics step, the way the grand
    //    stair's vents carry). The patches and the two carts (on a rail beside each edge of the deck: ice on the right, sand
    //    on the left) are pictures. This object sits at the glaze's foot on the bridge's middle line, its local z up the
    //    bridge.
    public sealed class GlazeBridge : MonoBehaviour, IIcePondPicture
    {
        [SerializeField] Renderer[] patches = new Renderer[0];   // [k]: the deck from k to k + 1 m under the crown
        [SerializeField] Transform sprayCart, sandCart;
        [SerializeField] Transform flap, hopper, gate, load, disc;   // their moving parts
        [SerializeField] float pitch;                                // the rails' (degrees): the parts are modelled level
        [SerializeField] float rise;                              // the glaze's rise over its length

        public int Pushes { get; private set; }
        public int Waves { get; private set; }         // of them, the wave's own
        public int Slips { get; private set; }
        readonly Dictionary<ICharacterDriver, float> wavedAt = new Dictionary<ICharacterDriver, float>();   // the wave's sound: once a wave

        public void Configure(Renderer[] glazePatches, Transform sprinkler, Transform sander, float glazeRise)
        {
            patches = glazePatches;
            sprayCart = sprinkler;
            sandCart = sander;
            rise = glazeRise;
        }

        public void ConfigureParts(Transform iceFlap, Transform sandHopper, Transform sandGate, Transform sandLoad, Transform sandDisc, float railPitch)
        {
            flap = iceFlap;
            hopper = sandHopper;
            gate = sandGate;
            load = sandLoad;
            disc = sandDisc;
            pitch = railPitch;
        }

        void FixedUpdate()
        {
            if (!ObstacleClock.Authority) return;
            double now = ObstacleClock.Now;
            float len = T.GlazeLen;
            Vector3 up = new Vector3(0f, rise, len).normalized;
            Vector3 centre = transform.TransformPoint(new Vector3(0f, rise * .5f + .8f, len * .5f));
            foreach (var driver in IcePondReach.Drivers(centre, new Vector3(T.BridgeW * .5f, 1.4f, len * .5f + .2f), transform.rotation))
            {
                var feet = transform.InverseTransformPoint(IcePondReach.Feet(driver));
                if (Mathf.Abs(feet.x) > T.BridgeW * .5f || feet.z < 0f || feet.z > len) continue;
                float deck = rise * feet.z / len;
                if (feet.y < deck - .3f || feet.y > deck + .7f) continue;   // in the air or off the deck
                float d = len - feet.z;
                if (!T.Glazed(now, d)) continue;
                bool wave = T.GlazeWaveAt(now, d);
                if (feet.y > deck + (wave ? T.WaveTop : .3f)) continue;   // jumped over it
                var wind = IcePondReach.Wind(driver);
                if (wind != null && wind.Blow(transform.TransformDirection(-up) * (wave ? T.WavePush : T.GlazePush)))
                {
                    Pushes++;
                    if (wave)
                    {
                        Waves++;
                        if (!wavedAt.TryGetValue(driver, out float at) || Time.time - at > 2f)
                            CourseHitSound.Hit(driver as Component, RoyalIcePondSound.HitWave, transform.TransformPoint(feet + Vector3.up * .3f), 1f);   // 12-27: heard on every PC
                        wavedAt[driver] = Time.time;
                    }
                }
                var slip = IcePondReach.Slips(driver);
                if (slip != null && slip.FloorSlip(T.GlazeSlip)) Slips++;
            }
        }

        void LateUpdate() => PosePicture(ObstacleClock.Now);

        // The glaze is drawn by RoyalIcePondWorks (the same stretch of deck, T.Glazed): the grey patches go.
        public void HidePatches()
        {
            foreach (var p in patches) if (p != null) p.enabled = false;
            patches = new Renderer[0];
        }

        public float Rise => rise;
        public Transform SprayCart => sprayCart;
        public Transform SandCart => sandCart;

        public void PosePicture(double time)
        {
            float len = T.GlazeLen;
            for (int k = 0; k < patches.Length; k++)
                if (patches[k] != null) patches[k].enabled = T.Glazed(time, Mathf.Min(k + .5f, len));
            double water = T.Mod(time, T.GlazeCycle), sand = T.Mod(time - T.GlazeHold, T.GlazeCycle);
            Place(sprayCart, T.CartAt(water, T.SheetV), len, T.CartRail, T.CartReady(water), water);
            Place(sandCart, T.CartAt(sand, T.SandV), len, -T.CartRail, T.CartReady(sand), sand);
            // (the parts' own axis lies along the rails; the mouth opens towards -x, the hopper tips towards +x)
            var level = Quaternion.Euler(-pitch, 0f, 0f);
            if (flap != null) flap.localRotation = level * Quaternion.Euler(0f, 0f, -T.FlapAt(water));
            if (hopper != null) hopper.localRotation = level * Quaternion.Euler(0f, 0f, -T.HopperAt(sand));
            if (gate != null) gate.localRotation = Quaternion.Euler(0f, 0f, T.GateAt(sand));
            if (load != null) load.localPosition = new Vector3(0f, -.03f - .13f * T.LoadOut(sand), 0f);
            if (disc != null) disc.localRotation = level * Quaternion.Euler(0f, T.DiscAt(sand), 0f);
        }

        // A cart `d` metres under the crown on its rail `x` beside the deck's middle; it shudders before it sets off.
        void Place(Transform cart, float d, float len, float x, float ready, double u)
        {
            if (cart == null) return;
            float z = len - Mathf.Max(0f, d);
            float shake = ready * Mathf.Sin((float)(u * 71.0));
            cart.localPosition = new Vector3(x, rise * z / len + .1f + .018f * Mathf.Abs(shake), z);
            cart.localRotation = Quaternion.Euler(0f, 0f, 2.2f * shake);
        }
    }

    // The ice: whoever stands on the band, the skating yard, the jetty or a floe is made slippery underfoot
    // (IFloorSlipReceiver: 미끌미끌's feel without its look and sound, the user 12-20), given again every 0.1 s and gone
    // a moment after stepping off. This object sits at
    // the frame's origin; the ice's colliders carry PondIce.
    public sealed class IceFloor : MonoBehaviour
    {
        [SerializeField] Vector3 min, max;   // the box (frame) the ice lies in
        [SerializeField] float slipSeconds = 1f;

        // How much of 미끌미끌's grip the ice way leaves (the user 12-26: "빙판길 약간만 더 미끄럽게"): the band, the skating
        // yard and the jetty; the floes keep all of it - on 1.6 m of ice a longer slide is a fall. (Not a constant: the
        // effects check puts it back to 1 to compare.)
        public static float WayGrip = .75f;

        float nextLook;
        static readonly RaycastHit[] down = new RaycastHit[16];

        public int Slips { get; private set; }

        public void Configure(Vector3 boxMin, Vector3 boxMax, float seconds)
        {
            min = boxMin;
            max = boxMax;
            slipSeconds = seconds;
        }

        void FixedUpdate()
        {
            if (!ObstacleClock.Authority || Time.time < nextLook) return;
            nextLook = Time.time + .1f;
            Vector3 centre = transform.TransformPoint((min + max) * .5f), half = (max - min) * .5f;
            foreach (var driver in IcePondReach.Drivers(centre, half, transform.rotation))
            {
                // The nearest floor under the feet that is not the character itself.
                Vector3 feet = IcePondReach.Feet(driver);
                int n = Physics.RaycastNonAlloc(feet + Vector3.up * .4f, Vector3.down, down, .9f, ~0, QueryTriggerInteraction.Ignore);
                Collider floor = null;
                float best = float.PositiveInfinity;
                for (int i = 0; i < n; i++)
                {
                    if (down[i].distance >= best || down[i].collider.GetComponentInParent<ICharacterDriver>() != null) continue;
                    best = down[i].distance;
                    floor = down[i].collider;
                }
                if (floor == null || floor.GetComponentInParent<PondIce>() == null) continue;
                var slip = IcePondReach.Slips(driver);
                float grip = floor.GetComponentInParent<PondFloe>() != null ? 1f : WayGrip;
                if (slip != null && slip.FloorSlip(slipSeconds, grip)) Slips++;
            }
        }
    }

    // A mark on the pond's ice (the band, the jetty, the floes): IceFloor makes whoever stands on it slippery.
    public sealed class PondIce : MonoBehaviour { }

}
