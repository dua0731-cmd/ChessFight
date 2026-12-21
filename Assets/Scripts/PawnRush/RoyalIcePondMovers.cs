using System;
using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;
using T = ChessFight.PawnRush.RoyalIcePondTimes;

namespace ChessFight.PawnRush
{
    // The royal ice pond's machines (왕실 얼음 연못, R1120 design v0.1 ① - ⑤ and ⑦; ⑥ the ice house's mats are in
    // RoyalIcePondHatches.cs). Every machine here runs on the shared obstacle clock - the same on every PC, no bytes online -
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

        // Seconds since saw i's cart last went over the point `s` metres out along its rail.
        public static float SincePass(double t, int i, float s)
        {
            float u = (float)Mod(t - SawShift[i], SawCycle), run = RailLen / SawV, best = float.PositiveInfinity;
            float p0 = SawPause + s / SawV, p1 = 2f * SawPause + run + (RailLen - s) / SawV;
            foreach (float p in new[] { p0, p1 })
            {
                float d = u - p;
                if (d < 0f) d += SawCycle;
                best = Mathf.Min(best, d);
            }
            return best;
        }

        // How far open the strip is at `s` (0 shut, 1 tilted open in the water): it opens just behind the cart, lies open
        // until SawOpen after the cart passed and floats back.
        public static float StripOpen(double t, int i, float s)
        {
            float since = SincePass(t, i, s);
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

        // ------------------------------------------------------------------ ⑤ the glazed bridge (the sprinkler and the sand cart)
        public const float BridgeA = 14f, BridgeW = 4f, GlazeR0 = 14f, GlazeR1 = 22f, GlazeY0 = 3.8f;
        public const float GlazeCycle = 10f, GlazeHold = 4f, SheetV = 8f, SandV = 8f, GlazePush = 2.5f, GlazeSlip = .3f;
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

        // The bridge's deck height `r` metres out from the pavilion's middle.
        public static float BridgeY(float r)
        {
            for (int i = 1; i < Bridge.Length; i++)
                if (r <= Bridge[i].x) return Mathf.Lerp(Bridge[i - 1].y, Bridge[i].y, Mathf.InverseLerp(Bridge[i - 1].x, Bridge[i].x, r));
            return Bridge[Bridge.Length - 1].y;
        }

        // ------------------------------------------------------------------ ⑥ the ice house (numbers here; the mats in RoyalIcePondHatches)
        public const float VaultMid = 44f, MatD = 2.6f, MatW = 3.5f, RibD = .8f, Pitch = MatD + RibD, Field = Rows * Pitch + RibD;
        public const int Rows = 5;
        public const float Sag = .3f, StripR0 = 43f, StripR1 = 50f, RoofThick = .25f, TankY = 2.6f, TankFloorY = .4f;
        public static float Deg(float metres) => metres / BankRun * Mathf.Rad2Deg;
        public static float VaultA0 => VaultMid - Deg(Field * .5f);
        public static float VaultA1 => VaultMid + Deg(Field * .5f);
        public static float StairDeg => Deg(3f);
        public static float RibA(int k) => VaultA0 + Deg(k * Pitch);
        public static float RowA(int row) => VaultA0 + Deg(RibD + row * Pitch);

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
    public sealed class PondFloe : RampartMover
    {
        [SerializeField] int ring, index;

        float tilt;
        Vector3 tiltAxis = Vector3.forward;
        float nextLook;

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
            offset = T.Dir(a) * T.RingR[ring];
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
            base.FixedUpdate();
        }
    }

    // ④ The pavilion's roof: the sweep cart on its ring rail goes round on the clock (turned by the finial's wind vane,
    //    which also turns the paddles under the pavilion); the snow it pushes over the eave falls for SnowFall at each spot
    //    and knocks whoever is climbing the wall under it off (once a pass). Pictures but for that. This object sits at the
    //    pavilion's middle on the ice.
    public sealed class EaveSnow : MonoBehaviour, IIcePondPicture
    {
        [SerializeField] Transform cart, curtain, vane;
        [SerializeField] Transform[] paddles = new Transform[0];

        readonly Dictionary<ICharacterDriver, float> hitAt = new Dictionary<ICharacterDriver, float>();

        public int Knocked { get; private set; }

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
            Vector3 centre = transform.TransformPoint(new Vector3(0f, T.EaveY * .5f + .2f, 0f));
            foreach (var driver in IcePondReach.Drivers(centre, new Vector3(T.RPav + 1f, T.EaveY * .5f + .3f, T.RPav + 1f), transform.rotation))
            {
                var feet = transform.InverseTransformPoint(IcePondReach.Feet(driver));
                float r = new Vector2(feet.x, feet.z).magnitude;
                if (r < T.RPav - .2f || r > T.RPav + 1.1f || feet.y < .3f || feet.y > T.EaveY - .2f) continue;   // on the wall, not on a floe or the roof
                float deg = (float)T.Mod(Mathf.Atan2(feet.z, feet.x) * Mathf.Rad2Deg, 360.0);
                if (!T.SnowFalling(now, deg)) continue;
                if (hitAt.TryGetValue(driver, out float at) && Time.time - at < 2f) continue;
                var hits = IcePondReach.Hits(driver);
                if (hits == null) continue;
                hitAt[driver] = Time.time;
                hits.ApplyHit(transform.TransformDirection(new Vector3(feet.x, -.6f * r, feet.z).normalized * 3f), .4f, 0f, true);
                Knocked++;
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
                if (p != null) p.localRotation = Quaternion.Euler(0f, 0f, (float)T.Mod(time * 40.0, 360.0));
        }
    }

    // ⑤ The glazed bridge: the sprinkler at the crown sends a water sheet down the 8 m under it every GlazeCycle, the sand
    //    cart follows GlazeHold later. Whoever stands on the glaze is made slippery underfoot (IFloorSlipReceiver: no
    //    look or sound, the user 12-20) and carried down the slope (IWindReceiver, every physics step, the way the grand
    //    stair's vents carry). The patches and the two carts
    //    (on a rail beside the deck) are pictures. This object sits at the glaze's foot on the bridge's middle line, its
    //    local z up the bridge.
    public sealed class GlazeBridge : MonoBehaviour, IIcePondPicture
    {
        [SerializeField] Renderer[] patches = new Renderer[0];   // [k]: the deck from k to k + 1 m under the crown
        [SerializeField] Transform sprayCart, sandCart;
        [SerializeField] float rise;                              // the glaze's rise over its length

        public int Pushes { get; private set; }
        public int Slips { get; private set; }

        public void Configure(Renderer[] glazePatches, Transform sprinkler, Transform sander, float glazeRise)
        {
            patches = glazePatches;
            sprayCart = sprinkler;
            sandCart = sander;
            rise = glazeRise;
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
                var wind = IcePondReach.Wind(driver);
                if (wind != null && wind.Blow(transform.TransformDirection(-up) * T.GlazePush)) Pushes++;
                var slip = IcePondReach.Slips(driver);
                if (slip != null && slip.FloorSlip(T.GlazeSlip)) Slips++;
            }
        }

        void LateUpdate() => PosePicture(ObstacleClock.Now);

        public void PosePicture(double time)
        {
            float len = T.GlazeLen;
            for (int k = 0; k < patches.Length; k++)
                if (patches[k] != null) patches[k].enabled = T.Glazed(time, Mathf.Min(k + .5f, len));
            Place(sprayCart, T.SprayAt(time), len, T.BridgeW * .5f + .55f);
            Place(sandCart, T.SandAt(time), len, T.BridgeW * .5f + 1.35f);
        }

        // A cart `d` metres under the crown on its rail `x` beside the deck's middle; parked at the crown (d < 0).
        void Place(Transform cart, float d, float len, float x)
        {
            if (cart == null) return;
            float z = len - Mathf.Max(0f, d);
            cart.localPosition = new Vector3(x, rise * z / len + .1f, z);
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
                if (slip != null && slip.FloorSlip(slipSeconds)) Slips++;
            }
        }
    }

    // A mark on the pond's ice (the band, the jetty, the floes): IceFloor makes whoever stands on it slippery.
    public sealed class PondIce : MonoBehaviour { }

}
