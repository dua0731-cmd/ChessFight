using System;
using System.Collections.Generic;
using ChessFight.Gameplay;
using ChessFight.ProtectKing;
using UnityEngine;
using B = ChessFight.PawnRush.RoyalJewelWorkshopBuilder;
using T = ChessFight.PawnRush.RoyalJewelWorkshopTimes;

namespace ChessFight.PawnRush
{
    // The royal jewel workshop's clockwork (왕실 세공실, R1123 design v0.1 ① - ⑤; ⑥ ⑦ the prisms are in
    // RoyalJewelWorkshopPrisms.cs). Every machine here runs on the shared obstacle clock - the same on every PC, no bytes
    // online - and every number is jewel_workshop_layout.py's (ArtSource/PawnRush/RoyalJewelWorkshop), copied here when the
    // grey box was built; from now on these are the ones that count. What a machine does to a pawn (a push, a ride on a
    // light) is done only on the PC that simulates the characters (ObstacleClock.Authority). Grey-box changes from the
    // design (the design's grey-box section says why): the jewel stands on its plate's back edge so its light crosses the
    // plate at chest height (the design's "far side" left nothing over the plate to step into); the carts ease in and out
    // of their stops; the hanging stone is 4.1 m long (the design's 3.2 left a 0.6 m walk-through beside it); the chain
    // loop's frame passes under a light whose end is on the loop's south side (27.5, 104.8), not in its middle. After the
    // user's first run (12-20) the west sieve row became the raw-stone claws (RoyalJewelWorkshopClaws.cs) and the lights
    // stay put and are ridden (RoyalJewelWorkshopRide.cs).
    public static partial class RoyalJewelWorkshopTimes
    {
        public static double Mod(double a, double n) { double r = a % n; return r < 0.0 ? r + n : r; }
        public static int Wrap(long a, int n) { long r = a % n; return (int)(r < 0 ? r + n : r); }
        public static float Ease(float k) { k = Mathf.Clamp01(k); return k * k * (3f - 2f * k); }
        static float Wave(double t, double period, double shift = 0.0) => (float)Math.Sin(2.0 * Math.PI * Mod(t, period) / period + shift);

        // ------------------------------------------------------------------ ① the swinging sieves (the stone yard, 0 m)
        // Big sieves (SieveL along the way x SieveW across) hang on four ropes from a shaft and swing fore and aft along the
        // way, SieveA each side every SieveT; neighbours swing in opposite phase, so the gaps between them open and close by
        // turns. Under them a pit of jewel dust (the claws' beside their causeway is the same). One line since the user's
        // first run (12-20): the west row is the raw-stone claws now.
        // R1123 (the user, 12-21: "흔들체 바닥과 원석 집게 바닥 높이를 더 낮춰주고 _ 같은 평평한 바닥 말고 메시 구조로 해서 좀 지형이
        // 있게 다듬어 고데드존설치해 땅에 닿고 돌아가는 게 아니라 떨어지는 와중에 돌아가게끔"): the pits are PitD deep now (was
        // 1.5 m, walked out of by a ramp), their ground a mesh of dust drifts PitBump high that rises PitRise against the walls,
        // and a dead zone PitKill under the yard catches a fall on the way down (R1234: back at the checkpoint before, Respawn later).
        public const float SieveL = 3f, SieveW = 5f, SieveT = 6f, SieveA = .45f, SieveGap = 1.6f, LipGap = 1.15f, SieveThick = .3f;
        // (12-21 again, "데드존이 좀 높아 약간만 아래로": PitKill 3 -> 4.5 m, a longer fall seen before it takes one.)
        public const float PitD = 8f, PitKill = 4.5f, PitBump = 1.1f, PitRise = 2.4f, PitCell = .8f;
        public static readonly Vector2[] LineStart = { new Vector2(-3f, 5f) };
        public static readonly Vector2[] LineDir = { new Vector2(-1f, 0f) };
        public static readonly int[] LineSieves = { 5 };

        public static float LineLength(int line) => 2f * LipGap + LineSieves[line] * SieveL + (LineSieves[line] - 1) * SieveGap;

        // How far along its line sieve k's middle is at rest, and where that is (x, z).
        public static float SieveRest(int k) => LipGap + SieveL * .5f + k * (SieveL + SieveGap);
        public static Vector2 SieveAt(int line, int k) => LineStart[line] + LineDir[line] * SieveRest(k);

        // How far sieve k is swung along its line's way (odd sieves in opposite phase).
        public static float SieveShift(int k, double t) => SieveA * Wave(t, SieveT, k % 2 == 1 ? Math.PI : 0.0);

        // Gap j of a line: 0 = the start lip to sieve 0, n = the last sieve to the far lip.
        public static float SieveGapAt(int line, int j, double t)
        {
            int n = LineSieves[line];
            if (j == 0) return LipGap + SieveShift(0, t);
            if (j == n) return LipGap - SieveShift(n - 1, t);
            return SieveGap + SieveShift(j, t) - SieveShift(j - 1, t);
        }

        // ------------------------------------------------------------------ ② the notched pedestal (beam 1)
        // The first jewel's pedestal turns one notch of three every PedStep (PedTurn turning, PedDwell still). In notch
        // PedRight its light ends in the gold frame on the cutting loft; in the other two it aims further east (NotchYaw)
        // and ends on the hall's east wall.
        public const float PedTurn = .8f, PedDwell = 2.5f, PedStep = PedTurn + PedDwell;
        public const int Notches = 3, PedRight = 1;
        public static readonly float[] NotchYaw = { 17f, 0f, 33f };

        public static long PedClick(double t) => (long)Math.Floor(t / PedStep);

        // Degrees east of the frame's line the light aims at t (in a turn, from the last notch's to this one's).
        public static float PedOffset(double t)
        {
            long k = PedClick(t);
            double u = t - k * (double)PedStep;
            float to = NotchYaw[Wrap(k, Notches)];
            if (u >= PedTurn) return to;
            return Mathf.Lerp(NotchYaw[Wrap(k - 1, Notches)], to, Ease((float)(u / PedTurn)));
        }

        public static bool Beam1On(double t)
        {
            long k = PedClick(t);
            return Wrap(k, Notches) == PedRight && t - k * (double)PedStep >= PedTurn;
        }

        // The pedestal's own turn for the picture: 120 degrees a click.
        public static float PedSpin(double t)
        {
            long k = PedClick(t);
            double u = t - k * (double)PedStep;
            float done = u < PedTurn ? Ease((float)(u / PedTurn)) : 1f;
            return (Wrap(k - 1, Notches) + done) * 120f;
        }

        // ------------------------------------------------------------------ ④ the swinging mirror (beam 2)
        // A mirror panel on pulleys and a counterweight swings once every MirrorT: the second light's end slides along the
        // grinding loft's south lip MirrorSweep each side of the frame and is in it (FrameW) twice a swing.
        public const float MirrorT = 16f, MirrorSweep = 3.2f, FrameW = 2.5f;

        public static float MirrorSlide(double t) => MirrorSweep * Wave(t, MirrorT);
        public static bool Beam2On(double t) => Mathf.Abs(MirrorSlide(t)) <= FrameW * .5f;

        // ------------------------------------------------------------------ ⑤ end: the chain loop (beam 3)
        // The third light, bent at a fixed mirror, always ends at (Beam3X, LoopZ0) on the polishing loft. A catching frame
        // rides a chain loop round (LoopX0..LoopX1, LoopZ0..LoopZ1) once every LoopT and is under the light's end for LoopOn.
        public const float LoopT = 12f, LoopOn = 2f, LoopX0 = 24f, LoopX1 = 31f, LoopZ0 = 104.8f, LoopZ1 = 107.4f, Beam3X = 27.5f;
        public const float LoopLength = 2f * ((LoopX1 - LoopX0) + (LoopZ1 - LoopZ0));
        public const float LoopV = LoopLength / LoopT;

        // The point s metres round the loop (from its south-west corner, east along the south side) and the way it goes.
        public static Vector2 LoopPoint(float s, out Vector2 along)
        {
            float w = LoopX1 - LoopX0, d = LoopZ1 - LoopZ0;
            s = (float)Mod(s, LoopLength);
            if (s < w) { along = Vector2.right; return new Vector2(LoopX0 + s, LoopZ0); }
            s -= w;
            if (s < d) { along = Vector2.up; return new Vector2(LoopX1, LoopZ0 + s); }
            s -= d;
            if (s < w) { along = Vector2.left; return new Vector2(LoopX1 - s, LoopZ1); }
            s -= w;
            along = Vector2.down;
            return new Vector2(LoopX0, LoopZ1 - s);
        }

        // Where round the loop the frame is: under the light's end in the middle of each LoopOn.
        public static float FrameS(double t) => (float)Mod(LoopV * (Mod(t, LoopT) - LoopOn * .5) + (Beam3X - LoopX0), LoopLength);
        public static bool Beam3On(double t) => Mod(t, LoopT) < LoopOn;

        // ------------------------------------------------------------------ ③ the stone-saw carts (the cutting loft, 4.4 m)
        // Three gantry carts (CartLen along the rail x CartDepth across, a raw stone slung CartClear over the floor between
        // their posts) are pulled by a chain from the loading end (the strip's west lip) to the round saw at the east wall,
        // wait while it cuts and are pulled back: CartLoad at the lip, CartGo east, CartSaw at the saw, CartBack west. A cart
        // coming west pushes whoever is in its way towards the lip, and off it into the vats.
        public const float CartLen = 5f, CartDepth = 3f, CartClear = .7f, CartTop = 3.4f, CartStoneTop = 2.6f, CartStoneHalf = 2.05f;
        public const float CartLoad = 1.5f, CartGo = 2.5f, CartSaw = 2f, CartBack = 2f, CartT = CartLoad + CartGo + CartSaw + CartBack;
        public static readonly float[] CartAt = { 0f, 2.7f, 5.4f };
        public static readonly float[] CartZ = { 49f, 53.5f, 58f };
        public const float CartWEnd = B.StripX0 + CartLen * .5f, CartEEnd = B.HallX1 - CartLen * .5f;
        public const float CartPush = 4.5f, CartKnock = .7f;
        // What of it is solid, as jw_a04.cart has it: the posts' width; the wheels' trucks (their middle from the cart's, length
        // and height); the head's depth. CartTouch: how far before a part's west face it pushes one - its own touch, no more.
        public const float CartPost = .28f, CartWheelX = 2.035f, CartWheelLen = .87f, CartWheelTop = .86f, CartHead = .71f, CartTouch = .1f;

        static double CartU(int c, double t) => Mod(t + CartAt[c], CartT);

        // The cart's middle (x).
        public static float CartX(int c, double t)
        {
            float u = (float)CartU(c, t);
            if (u < CartLoad) return CartWEnd;
            u -= CartLoad;
            if (u < CartGo) return Mathf.Lerp(CartWEnd, CartEEnd, Ease(u / CartGo));
            u -= CartGo;
            if (u < CartSaw) return CartEEnd;
            u -= CartSaw;
            return Mathf.Lerp(CartEEnd, CartWEnd, Ease(u / CartBack));
        }

        public static bool CartBacking(int c, double t) => CartU(c, t) >= CartLoad + CartGo + CartSaw;
        public static long CartRound(int c, double t) => (long)Math.Floor((t + CartAt[c]) / CartT);

        // ------------------------------------------------------------------ ⑤ the grindstone row (the grinding loft, 8.8 m)
        // Ten upright grindstones half sunk in a water trough TroughD deep, their tops StoneOver over the loft and short step
        // blocks between them the only bridge. Belts from a shaft turn them so their tops run against the pawn at StoneV;
        // two belts are crossed (With) and run with it. Five go north on the strip, a corner, five go west on the wing.
        public const float StoneD = 3.5f, StoneW = 1.2f, StonePitch = 3.8f, StoneV = 1.2f, TroughD = 1.5f, StoneOver = .2f;
        public const float StepL = .9f, StepOver = .15f, StepDepth = .65f;
        // R1123 (12-25): how far under its face any water here (the troughs, the vats) takes one: in with a splash, not sunk
        // through; a foot between a stone and its step (0.17 m under the face at most) stays over it.
        public const float WaterKill = .3f;
        // R1234 (12-30, the user: "세공실 리스폰 기능 없이 바로 부활됨"): how long a fall into any of its pits, vats and troughs waits before
        // the way back, as every other map's does - long enough for the fall's notice and its count (PawnRushFallNotice). It was 0.
        public const float Respawn = 1.5f;
        public const int StoneN = 10, RowSplit = 5;
        public static readonly int[] With = { 2, 7 };

        public static bool RunsWith(int k) => Array.IndexOf(With, k) >= 0;

        // The way the pawn goes over stone k (x, z) and the stone's middle (x, z).
        public static Vector2 StoneWay(int k) => k < RowSplit ? Vector2.up : Vector2.left;
        public static Vector2 StoneAt(int k) => k < RowSplit
            ? new Vector2(B.RowX, B.Row1Z0 + (k + .5f) * StonePitch)
            : new Vector2(B.Row2X1 - (k - RowSplit + .5f) * StonePitch, B.Row2Z);

        // The top's speed along the pawn's way: against it unless the belt is crossed.
        public static float TopAlong(int k) => RunsWith(k) ? StoneV : -StoneV;

        // The stone's turn for the picture (degrees about its axis Cross(up, way): positive carries its top along the way).
        public static float StoneTurn(int k, double t) => (float)Mod(t * TopAlong(k) / (StoneD * .5) * Mathf.Rad2Deg, 360.0);

        // ------------------------------------------------------------------ the lights
        // Stepping into a jewel's light (the stretch over its plate, Mouth*, a gold ring on the plate) carries one along it
        // to the frame's landing (LightRides; with LightsFixed it always ends in its frame). Were it to end anywhere else the
        // light would scatter and drop one off the plate's front. BeamThick: a thin line (the user's 12-20 shots: the thick
        // white shafts covered the view; ridden, the camera is in it).
        public const float BeamThick = .16f, JewelUp = 1.1f, RingD = 1.6f;
        // The standing hoop where a light ends (12-21): big enough to ride through (a rider's hips RideUp over the light).
        public const float HoopR = 1.25f;
        public const float MouthFrom = .5f, MouthTo = 3.3f, MouthHalf = .7f, MouthLow = .1f, MouthHigh = 2.2f;
        public const float Hold = 1.2f;                // s a character is left alone after a light carried or scattered it
        public const float ScatterOut = 2.5f, ScatterClear = .8f;

        // ------------------------------------------------------------------ ⑥ ⑦ the prisms (RoyalJewelWorkshopPrisms.cs)
        public const float TipS = .6f, TipPush = 3f, TipKnock = 1f;
        public static readonly int[] Branches = { 3, 3 };
    }

    // The machines' pictures (ropes, cranks, the lights, the mirrors), posed from the clock each frame - and in Edit mode
    // for the validation's pictures.
    public interface IWorkshopPicture
    {
        void PosePicture(double time);
    }

    // Characters an overlap box meets, each once.
    static class WorkshopReach
    {
        static readonly Collider[] near = new Collider[512];
        static readonly List<ImportedObstacleActor> actors = new List<ImportedObstacleActor>();
        static readonly List<ICharacterDriver> drivers = new List<ICharacterDriver>();

        public static List<ImportedObstacleActor> Actors(Vector3 centre, Vector3 half, Quaternion turn)
        {
            actors.Clear();
            int n = Physics.OverlapBoxNonAlloc(centre, half, near, turn, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var actor = ImportedObstacleActor.Find(near[i]);
                if (actor != null && !actors.Contains(actor)) actors.Add(actor);
            }
            return actors;
        }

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

        // Drops a character off a ledge outward: thrown to `to` if it can be thrown, else hit there.
        public static void Throw(ICharacterDriver driver, Vector3 to, Vector3 outward, float clear)
        {
            var c = driver as Component;
            var who = c != null ? c.GetComponentInParent<ILaunchable>() : null;
            if (who != null)
            {
                who.Launch(LaunchPad.ArcVelocity(who.LaunchFrom, to, clear, -Physics.gravity.y));
                return;
            }
            var hits = c != null ? c.GetComponentInParent<IHitReceiver>() : null;
            if (hits != null) hits.ApplyHit(outward * 4f + Vector3.up * 2f, .8f, 0f, true);
        }
    }

    // ① A swinging sieve: this body (its top level with the lips at rest) swings along its line on the clock. Riders are
    //    carried (an Obstacle is an IMovingSurface). Its ropes are pictures, children of it. On top of the clock's swing it
    //    gives under whoever stands on it (12-25: SieveGive - the one part of its pose that is not the clock's).
    public sealed class SwingingSieve : RampartMover, IJumpSpringSurface
    {
        // Off: the clock's swing alone (a switch for comparing).
        public static bool Gives = true;

        public SieveGive Give { get; } = new SieveGive();

        [SerializeField] int line, index;
        [SerializeField] Vector3 along = Vector3.left;   // the line's way (this object's local frame: no turn from the frame)

        public int Line => line;
        public int Index => index;

        public void Configure(int lineIndex, int sieve, Vector3 way)
        {
            line = lineIndex;
            index = sieve;
            along = way;
        }

        protected override void Local(double time, out Vector3 offset, out Quaternion turn)
        {
            offset = along * T.SieveShift(index, time);
            turn = Quaternion.identity;
            Give.Pose(ref offset, ref turn);        // (as it gives now: a bot that asks for a later time gets this)
        }

        System.Func<Vector3, Vector3> speedAt;

        protected override void FixedUpdate()
        {
            base.FixedUpdate();
            // This step's pose is settled; what the pawns do to it shows in the next one's.
            if (Gives) Give.Step(transform, StartRotation, speedAt ??= PointVelocity, Time.fixedDeltaTime);
        }

        // A jump is measured from the floor it leaves, and this one is on its way down under whoever runs to its edge: half the
        // jumps off it went half as high. It gives that back, so a jump off a sieve is a jump off any floor (the swing is level).
        public float TakeJumpBonus(Vector3 from) => Gives ? Mathf.Max(0f, -PointVelocity(from).y) : 0f;
    }

    // ③ A stone-saw cart: this body (the gantry and the slung stone) runs along its rail on the clock; while it comes west it
    //    pushes whoever a post, a wheel or the stone comes against towards the lip (once a pass); one who stands between the
    //    posts and lower than the stone hangs (knocked down) is passed over (12-25: it pushed all before its whole front). Built at the loading end.
    public sealed class SawCart : RampartMover, IWorkshopPicture
    {
        [SerializeField] int index;
        [SerializeField] Transform saw;

        readonly HashSet<ImportedObstacleActor> pushed = new HashSet<ImportedObstacleActor>();
        long pushedRound = long.MinValue;

        public int Index => index;
        public int Pushed { get; private set; }

        public void Configure(int cart, Transform sawPicture)
        {
            index = cart;
            saw = sawPicture;
        }

        protected override void Local(double time, out Vector3 offset, out Quaternion turn)
        {
            offset = new Vector3(T.CartX(index, time) - T.CartWEnd, 0f, 0f);
            turn = Quaternion.identity;
        }

        protected override void FixedUpdate()
        {
            base.FixedUpdate();
            if (!ObstacleClock.Authority) return;
            double now = ObstacleClock.Now + phase;
            if (!T.CartBacking(index, now)) return;
            long round = T.CartRound(index, now);
            if (round != pushedRound) { pushed.Clear(); pushedRound = round; }
            float x = T.CartX(index, now), side = T.CartDepth * .5f - .15f;
            foreach (float z in new[] { -side, side })
            {
                Push(x - T.CartLen * .5f, 0f, T.CartTop, z, T.CartPost * .5f);                                  // the west posts, on their wheels
                Push(x + T.CartWheelX - T.CartWheelLen * .5f, 0f, T.CartWheelTop, z, T.CartPost * .5f);         // the east ones' wheels
            }
            Push(x - T.CartStoneHalf, T.CartClear + .05f, T.CartStoneTop, 0f, .8f);
        }

        // Whoever touches the west face at `west` of a part from `low` to `high` over the deck, `half` each side of z.
        void Push(float west, float low, float high, float z, float half)
        {
            var parent = transform.parent;
            Vector3 centre = parent.TransformPoint(new Vector3(west - T.CartTouch * .5f + .05f, B.SawY + (low + high) * .5f, T.CartZ[index] + z));
            foreach (var actor in WorkshopReach.Actors(centre, new Vector3(T.CartTouch * .5f + .05f, (high - low) * .5f, half), parent.rotation))
            {
                if (!actor.CanReceiveObstacle || !pushed.Add(actor)) continue;
                actor.AddObstacleHit(parent.TransformDirection(new Vector3(-T.CartPush, 1.5f, 0f)), T.CartKnock);
                CourseHitSound.Hit(actor.gameObject.transform, RoyalJewelWorkshopSound.HitCart, actor.Position, 1f);   // every PC hears it
                Pushed++;
            }
        }

        void LateUpdate() => PosePicture(ObstacleClock.Now + phase);

        // The saw at the east wall spins while its cart is there.
        public void PosePicture(double time)
        {
            if (saw == null) return;
            bool cutting = T.CartX(index, time) > T.CartEEnd - .05f;
            saw.localRotation = Quaternion.Euler(0f, 0f, cutting ? (float)T.Mod(time * 720.0, 360.0) : 0f);
        }
    }

    // ⑤ A grindstone's top: the stone (its collider, a child of this) stands still but says its top moves (IMovingSurface,
    //    like ConveyorBeltSurface), so a pawn on it is carried at TopAlong; only over the top's band, nowhere else. Its
    //    spokes (a picture) turn on the clock. This object is the stone's middle, its parent the workshop's frame.
    public sealed class GrindstoneTop : MonoBehaviour, IMovingSurface, IWorkshopPicture
    {
        const float TopBand = .45f, AlongBand = 1.1f, EdgeMargin = .08f;

        [SerializeField] int index;
        [SerializeField] Vector3 way = Vector3.forward;   // the pawn's way over it (the frame's)
        [SerializeField] Transform wheel;

        public int Index => index;
        public Vector3 Way => way;

        public void Configure(int stone, Vector3 pawnWay, Transform wheelPicture)
        {
            index = stone;
            way = pawnWay;
            wheel = wheelPicture;
        }

        public Vector3 PointVelocity(Vector3 worldPoint)
        {
            var frame = transform.parent;
            if (frame == null) return Vector3.zero;
            Vector3 p = frame.InverseTransformPoint(worldPoint) - transform.localPosition;
            Vector3 across = Vector3.Cross(Vector3.up, way);
            float r = T.StoneD * .5f;
            bool top = p.y >= r - TopBand && Mathf.Abs(Vector3.Dot(p, way)) <= AlongBand && Mathf.Abs(Vector3.Dot(p, across)) <= T.StoneW * .5f - EdgeMargin;
            return top ? frame.TransformDirection(way * T.TopAlong(index)) : Vector3.zero;
        }

        public Quaternion DeltaRotation => Quaternion.identity;

        void LateUpdate() => PosePicture(ObstacleClock.Now);

        public void PosePicture(double time)
        {
            if (wheel == null) return;
            wheel.localRotation = Quaternion.AngleAxis(T.StoneTurn(index, time), Vector3.Cross(Vector3.up, way));
        }
    }

    // ② ④ ⑤end One jewel's light: where it ends (with LightsFixed always in its frame; else on the clock - the pedestal's
    //    notch, the swinging mirror, the chain loop's frame), its pictures (one or two lines of light, the bright end, the
    //    pedestal, the mirror panel, the loop's frame), and the ride: whoever steps into the light over the plate (the mouth)
    //    is carried along it to the frame's landing (LightRides, R1123 after the first run: no teleport), or - were it to end
    //    elsewhere - thrown off the plate's front into the vat. Judged on ObstacleClock.Authority. This object sits at the
    //    workshop's origin (its frame).
    public sealed class JewelBeam : MonoBehaviour, IWorkshopPicture
    {
        public const int Pedestal = 0, Swinging = 1, Loop = 2;

        [SerializeField] int index;
        [SerializeField] Vector3 jewel, mirror, frameEnd, landing, plate;
        [SerializeField] float landingYaw;
        [SerializeField] Transform shaftA, shaftB, endDisc, pedestal, panel, loopFrame;

        readonly Dictionary<ICharacterDriver, double> held = new Dictionary<ICharacterDriver, double>();
        LightRides rides;
        LightRides.Way way;
        bool shown;

        public int Index => index;
        public Vector3 Jewel => jewel;
        public Vector3 Landing => landing;
        public Vector3 Plate => plate;
        public Vector3 FrameEnd => frameEnd;
        public int Carried { get; private set; }
        public int Scattered { get; private set; }
        public int FellOut { get; private set; }
        public event Action<ICharacterDriver, bool> Rode;

        public void Configure(int beam, Vector3 jewelPoint, Vector3 mirrorPoint, Vector3 frameEndPoint, Vector3 landingPoint, float landingFacing,
                              Vector3 plateMiddle, Transform first, Transform second, Transform end, Transform pedestalPicture, Transform mirrorPanel,
                              Transform loopFramePicture)
        {
            index = beam;
            jewel = jewelPoint;
            mirror = mirrorPoint;
            frameEnd = frameEndPoint;
            landing = landingPoint;
            landingYaw = landingFacing;
            plate = plateMiddle;
            shaftA = first;
            shaftB = second;
            endDisc = end;
            pedestal = pedestalPicture;
            panel = mirrorPanel;
            loopFrame = loopFramePicture;
        }

        public bool On(double t) => T.LightsFixed || (index == Pedestal ? T.Beam1On(t) : index == Swinging ? T.Beam2On(t) : T.Beam3On(t));
        bool Bent => index != Pedestal;
        LightRides Rides => rides != null ? rides : (rides = GetComponentInParent<LightRides>());

        // The way a ride takes (the frame's, at the hips' height, RideUp over the light's line): from the jewel along the
        // light (bent at the mirror) to its end in the frame, then down to the landing.
        public Vector3[] Corners()
        {
            Vector3 up = Vector3.up * T.RideUp;
            var c = new List<Vector3> { jewel + up };
            if (Bent) c.Add(mirror + up);
            c.Add(frameEnd + up);
            c.Add(landing + Vector3.up * T.HipsUp);
            return c.ToArray();
        }

        public LightRides.Way Way => way != null ? way : (way = new LightRides.Way(Corners()));

        void OnEnable()
        {
            if (shown || Rides == null) return;
            var c = Corners();
            var light = new Vector3[c.Length - 1];
            Array.Copy(c, light, light.Length);
            Rides.Show(light);
            shown = true;
        }

        // Where the light ends at t (the frame's: this object's frame).
        public Vector3 End(double t)
        {
            if (T.LightsFixed) return frameEnd;
            if (index == Swinging) return frameEnd + new Vector3(T.MirrorSlide(t), 0f, 0f);
            if (index == Loop) return frameEnd;
            float offset = T.PedOffset(t);
            if (Mathf.Abs(offset) < .01f) return frameEnd;
            // Off the frame's line: on to the hall's east wall, rising as it does towards the frame.
            Vector3 d = frameEnd - jewel;
            float flat = new Vector2(d.x, d.z).magnitude, rise = d.y / Mathf.Max(.1f, flat);
            float yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg + offset;
            Vector3 dir = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            float s = dir.x > .05f ? (B.HallX1 - jewel.x) / dir.x : 40f;
            return jewel + new Vector3(dir.x * s, rise * s, dir.z * s);
        }

        // The light's first leg's way over the plate (flat).
        public Vector3 MouthWay(double t)
        {
            Vector3 to = Bent ? mirror : End(t), d = to - jewel;
            d.y = 0f;
            return d.sqrMagnitude > 1e-4f ? d.normalized : Vector3.forward;
        }

        // The mouth: the stretch of light over the plate a pawn steps into (centre, half size, turn; this object's frame).
        public void Mouth(double t, out Vector3 centre, out Vector3 half, out Quaternion turn)
        {
            Vector3 way = MouthWay(t);
            centre = new Vector3(jewel.x, plate.y, jewel.z) + way * ((T.MouthFrom + T.MouthTo) * .5f) + Vector3.up * ((T.MouthLow + T.MouthHigh) * .5f);
            half = new Vector3(T.MouthHalf, (T.MouthHigh - T.MouthLow) * .5f, (T.MouthTo - T.MouthFrom) * .5f);
            turn = Quaternion.LookRotation(way, Vector3.up);
        }

        void FixedUpdate()
        {
            if (!ObstacleClock.Authority) return;
            double now = ObstacleClock.Now;
            Mouth(now, out Vector3 centre, out Vector3 half, out Quaternion turn);
            var inside = WorkshopReach.Drivers(transform.TransformPoint(centre), half, transform.rotation * turn);
            if (inside.Count == 0) return;
            bool on = On(now);
            var list = new List<ICharacterDriver>(inside);
            foreach (var driver in list)
            {
                if (held.TryGetValue(driver, out double until) && now < until) continue;
                if (Rides != null && (Rides.IsRiding(driver) || Rides.Used(driver, index))) continue;
                held[driver] = now + T.Hold;
                if (on) Carry(driver);
                else Scatter(driver);
            }
        }

        // Along the light to the frame's landing; one that cannot be carried through the air is put there at once, side by
        // side (four abreast, 0.8 m apart), facing the way on (the grey box's first way).
        void Carry(ICharacterDriver driver)
        {
            if (Rides != null && Rides.Begin(driver, Way, Done)) return;
            var facing = Quaternion.Euler(0f, landingYaw, 0f);
            Vector3 at = landing + facing * new Vector3((Carried % 4 - 1.5f) * .8f, 0f, 0f);
            driver.Teleport(transform.TransformPoint(at), transform.rotation * facing);
            Carried++;
            Rode?.Invoke(driver, true);
        }

        // A ride ended: set down at the landing, or out of the light into the vat.
        void Done(ICharacterDriver driver, bool landed)
        {
            held[driver] = ObstacleClock.Now + T.Hold;
            if (landed) { Carried++; Rides.Arrived(driver, index); }
            else FellOut++;
            Rode?.Invoke(driver, landed);
        }

        // Off the plate's front (north) into the vat.
        void Scatter(ICharacterDriver driver)
        {
            Vector3 feet = driver.FollowTarget != null ? transform.InverseTransformPoint(driver.FollowTarget.position) : plate;
            Vector3 to =new Vector3(feet.x, B.VatY, plate.z + B.PlateR + T.ScatterOut);
            WorkshopReach.Throw(driver, transform.TransformPoint(to), transform.TransformDirection(Vector3.forward), T.ScatterClear);
            Scattered++;
            Rode?.Invoke(driver, false);
        }

        void LateUpdate() => PosePicture(ObstacleClock.Now);

        public void PosePicture(double time)
        {
            Vector3 end = End(time);
            if (Bent)
            {
                Shaft(shaftA, jewel, mirror);
                Shaft(shaftB, mirror, end);
                if (panel != null)
                {
                    // The panel turned to bend the light: its normal halfway between the two legs.
                    Vector3 n = (jewel - mirror).normalized + (end - mirror).normalized;
                    if (n.sqrMagnitude > 1e-4f) panel.localRotation = Quaternion.LookRotation(n.normalized, Vector3.up);
                }
            }
            else
            {
                Shaft(shaftA, jewel, end);
                if (shaftB != null) shaftB.gameObject.SetActive(false);
            }
            if (endDisc != null) endDisc.localPosition = end;
            if (pedestal != null) pedestal.localRotation = Quaternion.Euler(0f, T.PedSpin(T.LightsFixed ? T.PedRight * (double)T.PedStep + T.PedTurn : time), 0f);
            if (loopFrame != null)
            {
                Vector2 p = T.LoopPoint(T.FrameS(T.LightsFixed ? T.LoopOn * .5 : time), out Vector2 along);
                loopFrame.localPosition = new Vector3(p.x, loopFrame.localPosition.y, p.y);
                loopFrame.localRotation = Quaternion.LookRotation(new Vector3(along.x, 0f, along.y), Vector3.up);
            }
        }

        // A shaft of light from a to b: a box along it.
        // A line of light from a to b (this object's frame), leaving out the stretch near the camera (LightLine).
        static void Shaft(Transform shaft, Vector3 a, Vector3 b)
        {
            if (shaft == null) return;
            bool on = (b - a).magnitude > .05f;
            if (shaft.gameObject.activeSelf != on) shaft.gameObject.SetActive(on);
            if (!on) return;
            var line = shaft.GetComponent<LightLine>();
            if (line == null) line = shaft.gameObject.AddComponent<LightLine>();
            line.Set(a, b, T.BeamThick);
        }
    }
}
