using System;
using System.Collections.Generic;
using ChessFight.Gameplay;
using ChessFight.ProtectKing;
using UnityEngine;
using B = ChessFight.PawnRush.KingsCabinetBuilder;
using T = ChessFight.PawnRush.KingsCabinetTimes;

namespace ChessFight.PawnRush
{
    // The King's cabinet's clockwork (국왕 집무실, R1111 design v0.1 ① - ⑤; ⑥ the department baskets are in
    // KingsCabinetBaskets.cs). Every machine here runs on the shared obstacle clock - the same on every PC, no bytes online -
    // and every number is kings_cabinet_layout.py's (ArtSource/PawnRush/KingsCabinet), copied here when the grey box was
    // built; from now on these are the ones that count. What a machine does to a pawn (a push, a throw, a slip) is done
    // only on the PC that simulates the characters (ObstacleClock.Authority). Grey-box changes from the design (the
    // design's grey-box section says why): the hatches' sill 0.5 -> 0.2 m and their opening 1.0 -> 1.1 m tall (a belly
    // dive barely lifts), each sorting row a 1.1 m table with its 3 m rack on the table's middle 0.8 m, the re-sort bins
    // left over their two sides only (BinRim thick: a climb cannot top out on a 0.15 m wall), the scroll rods' top 1.6 m
    // over the bench and 1.2 m off its face (ReelTop, ReelZ).
    public static class KingsCabinetTimes
    {
        public static double Mod(double a, double n) { double r = a % n; return r < 0.0 ? r + n : r; }
        public static int Wrap(long a, int n) { long r = a % n; return (int)(r < 0 ? r + n : r); }
        public static float Ease(float k) { k = Mathf.Clamp01(k); return k * k * (3f - 2f * k); }

        // ------------------------------------------------------------------ ① the numbered belt queue (the petition yard)
        // Six lines of brass posts every 2 m cross the yard (x -24 .. 24) with double velvet belts; in each line two gates
        // (2 m spans) are open at a time. At every click of the number board (every Step) the older of a line's two open
        // gates shuts - its belts shoot across and throw whoever is in it back to the side they were on - and the next
        // gate of the line's fixed order opens. A green flag rises on the gate about to open and a red one on the gate about
        // to shut, FlagWarn before the click. The orders keep a line's two open gates apart (8 to 40 m).
        public static readonly float[] LinesZ = { 5f, 9f, 13f, 17f, 21f, 25f };
        static readonly float[] Six = { -20f, -12f, -4f, 4f, 12f, 20f }, Five = { -16f, -8f, 0f, 8f, 16f };
        public static float[] GatesX(int line) => line % 2 == 0 ? Six : Five;
        public static readonly int[][] GateSeq =
        {
            new[] { 0, 5, 1, 4, 2, 3 }, new[] { 0, 4, 1, 3, 2 }, new[] { 5, 0, 4, 1, 3, 2 },
            new[] { 4, 0, 3, 1, 2 }, new[] { 2, 5, 0, 3, 1, 4 }, new[] { 0, 4, 1, 3, 2 },
        };
        public const float QueueX0 = -24f, QueueX1 = 24f, PostEvery = 2f, GateW = 2f, PostD = .16f, PostH = 1.6f, BeltLow = .6f, BeltHigh = 1.5f;
        public const float Step = 3f, FlagWarn = .8f, BeltShoot = .25f, BeltSettle = .15f, BeltPush = 4f, BeltKnock = .6f;

        public static long Click(double t) => (long)Math.Floor(t / Step);

        // The m-th gate of a line's order (counting clicks from clock 0) is open from click m - 1 to click m + 1.
        public static int GateOf(int line, long m) => GateSeq[line][Wrap(m, GateSeq[line].Length)];

        public static bool GateOpen(int line, int gate, double t)
        {
            long n = Click(t);
            return GateOf(line, n) == gate || GateOf(line, n + 1) == gate;
        }

        // The order number m of the gate's last open spell to have ended by t (it shut at (m + 1) * Step).
        public static long LastShut(int line, int gate, double t)
        {
            long n = Click(t);
            int len = GateSeq[line].Length;
            for (long m = n - 1; m >= n - 1 - len; m--)
                if (GateOf(line, m) == gate) return m;
            return n - 1 - len;
        }

        // 0 .. 1: how far across the gate its belts are (1: shut). They snap back into the posts' reels as it opens and
        // shoot across as it shuts, each in BeltShoot.
        public static float Belt(int line, int gate, double t)
        {
            long n = Click(t);
            long m = GateOf(line, n) == gate ? n : GateOf(line, n + 1) == gate ? n + 1 : long.MinValue;
            if (m != long.MinValue) return 1f - Ease((float)((t - (m - 1) * (double)Step) / BeltShoot));
            return Ease((float)((t - (LastShut(line, gate, t) + 1) * (double)Step) / BeltShoot));
        }

        // The flag on a gate's posts: 1 green (it opens at the next click), 2 red (it shuts at the next click), 0 none.
        public static int Flag(int line, int gate, double t)
        {
            long n = Click(t);
            if (t - n * (double)Step < Step - FlagWarn) return 0;
            if (GateOf(line, n + 2) == gate) return 1;
            if (GateOf(line, n) == gate) return 2;
            return 0;
        }

        // ------------------------------------------------------------------ ② the counter hatches (the barred counter wall)
        // Under the counter's barred windows twelve hatches are lifted by rods from the cams of one long shaft under the
        // eaves: the shaft turns once every CamCycle and the cams lift the hatches in a spread-out order (0, 5, 10, 3, 8, ...),
        // each for HatchOpen - about three up at a time. A dropping hatch knocks whoever is in it back out into the yard.
        public const int Hatches = 12, HatchOrder = 5;
        public const float HatchX0 = -22f, HatchEvery = 4f, HatchW = 1f, HatchH = 1.1f, HatchSill = .2f;
        public const float CamCycle = 5f, HatchOpen = 1.3f, HatchRise = .15f, HatchDrop = .12f, HatchPush = 3.5f, HatchKnock = .8f;

        public static float HatchX(int i) => HatchX0 + HatchEvery * i;
        public static double HatchPhase(int i) => HatchOrder * i % Hatches * (double)CamCycle / Hatches;

        // Seconds into hatch i's turn of the shaft: HatchRise rising (ending at its phase), HatchOpen up, HatchDrop dropping.
        static float HatchU(int i, double t) => (float)Mod(t - HatchPhase(i) + HatchRise, CamCycle);

        // 0 .. 1: how far the hatch is lifted (1: open).
        public static float HatchLift(int i, double t)
        {
            float u = HatchU(i, t);
            if (u < HatchRise) return Ease(u / HatchRise);
            u -= HatchRise;
            if (u < HatchOpen) return 1f;
            u -= HatchOpen;
            return u < HatchDrop ? 1f - Ease(u / HatchDrop) : 0f;
        }

        public static bool HatchUp(int i, double t) => HatchLift(i, t) > .999f;

        public static bool HatchDropping(int i, double t)
        {
            float u = HatchU(i, t) - HatchRise - HatchOpen;
            return u >= 0f && u < HatchDrop + .05f;
        }

        public static long HatchRound(int i, double t) => (long)Math.Floor((t - HatchPhase(i) + HatchRise) / CamCycle);

        // The cam shaft's turn (degrees); each cam on it is set back by its hatch's phase.
        public static float Shaft(double t) => (float)(Mod(t, CamCycle) / CamCycle * 360.0);

        // ------------------------------------------------------------------ ③ the sorting flip boards (the sorting hall)
        // A sprung board on a turntable flush with the floor. The turntable faces 'next office' (forward) and 're-sort'
        // (back) by turns, and at the end of each facing the board's latch lets go: whoever stands on it is flung that way -
        // forward over the sorting row into the next aisle (the last board: up onto the registry loft), back into the re-sort
        // bin behind it. One turn of the cycle: FlipTurn to forward, FlipFwd facing forward, (snap), FlipTurn to back,
        // FlipBack facing back, (snap).
        // Structure B (R1126): the boards lift the way up the fan-shaped sorting hall's three steps (a third of 4.4 m each).
        // The first on the reception floor throws east onto step 1; the second on step 1 (16 degrees before the fan's
        // half-way riser, on the way's middle radius) throws on round onto step 2; the third on step 2 (14 degrees before
        // the fan's end) throws west onto the registry and scriptorium floor (4.4 m). Each board faces its landing; a
        // board's height is its floor's (its bin stands on the same floor).
        public static readonly Vector3[] BoardAt = { new Vector3(9.5f, 0f, 38f), new Vector3(34.457f, B.Step1, 48.141f), new Vector3(24.387f, B.Step2, 65.584f) };
        public static readonly float[] BoardYaw = { 90f, 1f, 273.85f };               // forward: east, north (round the fan), west
        public static readonly Vector3[] LandAt = { new Vector3(16.5f, B.Step1, 38f), new Vector3(34.584f, B.Step2, 55.387f), new Vector3(18.2f, B.LoftY, 66f) };
        // The forward arc's top (the frame's height): 3.8 m over the board's floor, over the sorting counters (1.1 m).
        public static readonly float[] FlingTop = { 3.8f, B.Step1 + 3.8f, B.Step2 + 3.8f };
        // BackTop: the back fling's top (grey box 2.4 -> 2.6 m: from the board's far end the feet passed the bin's 1.5 m front
        // wall by 0.15 m).
        public const float BoardW = 2f, BoardD = 1.4f, TableD = 3f, BoardTop = .3f, BackTop = 2.6f;
        public const float FlipTurn = .6f, FlipFwd = 1.2f, FlipBack = 1.8f, FlipCycle = 2f * FlipTurn + FlipFwd + FlipBack;
        public static readonly float[] FlipAt = { 0f, 1.3f, 2.6f };
        public const float BinNear = 1.6f, BinFar = 3.6f, BinHalf = 1.2f, BinH = 1.5f, BinWall = .15f, BinRim = .55f, SnapWindow = .12f;

        static float FlipU(int k, double t) => (float)Mod(t - FlipAt[k], FlipCycle);

        // The turntable's turn from facing forward (degrees, always the same way round).
        public static float FlipYaw(int k, double t)
        {
            float u = FlipU(k, t);
            if (u < FlipTurn) return 180f + 180f * Ease(u / FlipTurn);
            u -= FlipTurn;
            if (u < FlipFwd) return 0f;
            u -= FlipFwd;
            if (u < FlipTurn) return 180f * Ease(u / FlipTurn);
            return 180f;
        }

        // The next snap flings forward (from the back snap until the forward snap).
        public static bool FlipNextForward(int k, double t) => FlipU(k, t) < FlipTurn + FlipFwd;

        // The last snap at or before t: its time, a key (one per snap) and whether it flung forward.
        public static double LastSnap(int k, double t, out long key, out bool forward)
        {
            long round = (long)Math.Floor((t - FlipAt[k]) / FlipCycle);
            double at = round * (double)FlipCycle + FlipAt[k];
            forward = t - at >= FlipTurn + FlipFwd;
            key = round * 2 + (forward ? 1 : 0);
            return forward ? at + FlipTurn + FlipFwd : at;
        }

        // ------------------------------------------------------------------ ④ the ink cart (the scriptorium, 4.4 m)
        // An ink cart hangs from a rail under the ceiling and runs round the scribes' desks filling their inkwells: out from
        // the tank to the loft wall at InkV, a pause there (it tips in the pause's middle and splashes the wall), back, a
        // pause at the tank. It sloshes as it goes: the floor under the rail is fresh ink for InkDry after it passes, and
        // fresh ink makes feet slippery (the skills' 미끌미끌). Inked boards of the loft wall cannot be held; a blotter on a
        // rail along the wall's top slides down the inked columns one at a time and leaves each clean.
        // Structure B (R1126): the rail is one straight run west along the registry and scriptorium floor's middle, from
        // the tank by the scribes' desks to a metre short of the ink wall (32.5 m; it was 48.5 m round two corners). The
        // cart's speed is set so that a run takes what it took (12.125 s): the cycle, the splashes and the blotter keep
        // their times. The wall's six columns are 1.5 m (they were 2 m): the wall is the floor's whole 9 m width.
        public static readonly Vector2[] InkRail = { new Vector2(15f, 66f), new Vector2(-17.5f, 66f) };
        public const float InkLen = 32.5f, InkV = InkLen / 12.125f, InkPause = 1.5f, InkRun = InkLen / InkV, InkCycle = 2f * (InkRun + InkPause);
        public const float InkDry = 10f, InkHalf = 1.6f, SlipS = 1f, RailY = 8.3f, CartDrop = 1.6f;
        public const int WallCols = 6, SplashCols = 4;
        public const float BlotCol = 2.5f, ColW = 1.5f, SplashPush = 1.6f, SplashKnock = .5f;

        // The point s metres along the rail from the tank (x, z) and the rail's way there.
        public static Vector2 RailPoint(float s, out Vector2 along)
        {
            for (int i = 1; i < InkRail.Length; i++)
            {
                Vector2 a = InkRail[i - 1], d = InkRail[i] - a;
                float len = d.magnitude;
                along = d / len;
                if (s <= len || i == InkRail.Length - 1) return a + along * Mathf.Clamp(s, 0f, len);
                s -= len;
            }
            along = Vector2.up;
            return InkRail[0];
        }

        // How far along the rail the point nearest (x, z) is, and how far off the rail (x, z) is.
        public static float RailNearest(Vector2 p, out float off)
        {
            float best = float.MaxValue, at = 0f, s0 = 0f;
            for (int i = 1; i < InkRail.Length; i++)
            {
                Vector2 a = InkRail[i - 1], d = InkRail[i] - a;
                float len = d.magnitude, k = Mathf.Clamp01(Vector2.Dot(p - a, d) / (len * len));
                float dist = Vector2.Distance(p, a + d * k);
                if (dist < best) { best = dist; at = s0 + k * len; }
                s0 += len;
            }
            off = best;
            return at;
        }

        // The cart's place along the rail, and its tip (0 .. 1, at the wall end).
        public static float Cart(double t, out float tip)
        {
            float u = (float)Mod(t, InkCycle);
            tip = 0f;
            if (u < InkRun) return InkV * u;
            u -= InkRun;
            if (u < InkPause) { tip = Mathf.Sin(Mathf.PI * u / InkPause); return InkLen; }
            u -= InkPause;
            if (u < InkRun) return InkLen - InkV * u;
            return 0f;
        }

        // When the cart was last over the point s along the rail (at or before t): out at s / InkV, back at InkRun + InkPause
        // + (InkLen - s) / InkV in each turn; over the wall end the whole pause there.
        public static double LastOver(float s, double t)
        {
            double c0 = Math.Floor(t / InkCycle) * InkCycle, u = t - c0;
            bool end = s >= InkLen - .01f;
            double outAt = end ? InkRun : s / InkV, backAt = end ? InkRun + InkPause : InkRun + InkPause + (InkLen - s) / InkV;
            if (end && u >= outAt && u < backAt) return t;
            if (u >= backAt) return c0 + backAt;
            if (u >= outAt) return c0 + outAt;
            return c0 - InkCycle + backAt;
        }

        public static bool Wet(float s, double t) => t - LastOver(s, t) < InkDry;

        // The splashes: the n-th in the middle of the n-th pause at the wall. It inks SplashCols of the wall's WallCols
        // columns from column 2n on (round the wall: the two left clean move on each time), and the blotter cleans them in
        // that order, BlotCol each.
        public static long SplashNo(double t) => (long)Math.Floor((t - InkRun - InkPause * .5) / InkCycle);
        public static double SplashAt(long n) => n * (double)InkCycle + InkRun + InkPause * .5;

        public static bool Inked(int column, double t)
        {
            long n = SplashNo(t);
            double since = t - SplashAt(n);
            int j = Wrap(column - 2 * n, WallCols);
            return j < SplashCols && since < (j + 1) * (double)BlotCol;
        }

        // The column the blotter is on (-1: up at its rail's end) and how far down it is (0 .. 1).
        public static int Blotting(double t, out float k)
        {
            long n = SplashNo(t);
            double since = t - SplashAt(n);
            int j = (int)Math.Floor(since / BlotCol);
            k = 0f;
            if (j < 0 || j >= SplashCols) return -1;
            k = (float)((since - j * (double)BlotCol) / BlotCol);
            return Wrap(2 * n + j, WallCols);
        }

        // ------------------------------------------------------------------ ⑤ the notice-scroll reels (gallery -> bench)
        // Three clockwork reels on the ministers' bench railing let long notice scrolls down into the narrow gallery and wind
        // them up again: a pawn jumps for a scroll's weighted bottom rod (grab only), is wound up and swung onto the bench.
        // Structure B (R1126): these are in the reels' own frame (KingsCabinetBuilder.ReelFrameAt, its +z the cabinet's east):
        // the gallery they hang over is the ministers' gallery's east end, the bench they throw onto the partition's top.
        public static readonly float[] ReelX = { -3.3f, -2f, -.7f };
        // Grey box (R1111): the rod's top 1.6 m over the bench (the design's 0.3) and 1.2 m off the bench's face (0.4): with
        // the design's, a rider hanging under the rod was thrown into the bench's face 0.25 - 0.76 m under its top.
        public const float ReelZ = 96.8f, RodLow = .8f, ReelTop = B.BenchY + 1.6f - B.UpperY;
        public const float ReelDown = 2.2f, ReelDwell = 1.4f, ReelUp = 3.2f, ReelHold = 1f, ReelCycle = ReelDown + ReelDwell + ReelUp + ReelHold;
        public const float RodL = 1f, RodD = .14f, RodReach = .9f, ThrowClear = .7f, BenchLandZ = 100.2f;

        public static double ReelAt(int i) => i * (double)ReelCycle / ReelX.Length;
        static float ReelU(int i, double t) => (float)Mod(t - ReelAt(i), ReelCycle);

        // The rod's height over the gallery floor.
        public static float Rod(int i, double t)
        {
            float u = ReelU(i, t);
            if (u < ReelDown) return Mathf.Lerp(ReelTop, RodLow, Ease(u / ReelDown));
            u -= ReelDown;
            if (u < ReelDwell) return RodLow;
            u -= ReelDwell;
            if (u < ReelUp) return Mathf.Lerp(RodLow, ReelTop, Ease(u / ReelUp));
            return ReelTop;
        }

        public static bool RodAtTop(int i, double t) => ReelU(i, t) >= ReelDown + ReelDwell + ReelUp;
        public static long ReelRound(int i, double t) => (long)Math.Floor((t - ReelAt(i)) / ReelCycle);
    }

    // The machines' signal pictures (flags, warning paint, the cart, the scrolls), posed from the clock each frame - and
    // in Edit mode for the validation's pictures.
    public interface ICabinetPicture
    {
        void PosePicture(double time);
    }

    // Characters an overlap box meets, each once.
    static class CabinetReach
    {
        static readonly Collider[] near = new Collider[256];
        static readonly List<ImportedObstacleActor> actors = new List<ImportedObstacleActor>();
        static readonly List<ILaunchable> launchables = new List<ILaunchable>();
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

        public static List<ILaunchable> Launchables(Vector3 centre, Vector3 half, Quaternion turn)
        {
            launchables.Clear();
            int n = Physics.OverlapBoxNonAlloc(centre, half, near, turn, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var one = near[i].GetComponentInParent<ILaunchable>();
                if (one != null && !launchables.Contains(one)) launchables.Add(one);
            }
            return launchables;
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

        // Where a character's feet are (its launch point when it has one).
        public static Vector3 Feet(ICharacterDriver driver)
        {
            var launch = (driver as Component)?.GetComponentInParent<ILaunchable>();
            return launch != null ? launch.LaunchFrom : driver.FollowTarget.position;
        }
    }

    // ① One line of the belt queue: its gates' belts (a collider each, switched on the clock), their pictures and flags.
    //    This object sits at the line's middle on the yard floor (x 0, z the line's).
    public sealed class BeltLine : MonoBehaviour, IRampartPreview, ICabinetPicture
    {
        [SerializeField] int line;
        [SerializeField] BoxCollider[] gates = new BoxCollider[0];
        [SerializeField] Transform[] belts = new Transform[0];     // [gate * 2 + 0 low, 1 high]: scaled along x from the west post
        [SerializeField] Renderer[] flags = new Renderer[0];       // [gate * 2 + post]
        [SerializeField] Material green, red;

        long[] pushed;

        public int Line => line;
        public int Gates => gates.Length;
        public int Pushed { get; private set; }

        public void Configure(int index, BoxCollider[] gateBelts, Transform[] beltPictures, Renderer[] flagPictures, Material greenFlag, Material redFlag)
        {
            line = index;
            gates = gateBelts;
            belts = beltPictures;
            flags = flagPictures;
            green = greenFlag;
            red = redFlag;
        }

        public bool Shut(int gate) => gates[gate].enabled;

        void Awake()
        {
            pushed = new long[gates.Length];
            for (int g = 0; g < pushed.Length; g++) pushed[g] = long.MinValue;
        }

        void FixedUpdate()
        {
            double now = ObstacleClock.Now;
            for (int g = 0; g < gates.Length; g++)
            {
                if (gates[g] == null) continue;
                bool open = T.GateOpen(line, g, now);
                long m = open ? long.MinValue : T.LastShut(line, g, now);
                double since = open ? -1.0 : now - (m + 1) * (double)T.Step;
                gates[g].enabled = !open && since >= T.BeltSettle;
                if (open || !ObstacleClock.Authority || since > .3 || pushed[g] == m) continue;
                pushed[g] = m;
                // The belts shoot across: whoever is in the gate goes back to the side they were on.
                var box = gates[g].transform;
                Vector3 half = new Vector3(T.GateW * .5f, 1f, .55f);
                foreach (var actor in CabinetReach.Actors(transform.TransformPoint(new Vector3(box.localPosition.x, 1f, 0f)), half, transform.rotation))
                {
                    if (!actor.CanReceiveObstacle) continue;
                    Vector3 local = transform.InverseTransformPoint(actor.Position);
                    if (Mathf.Abs(local.x - box.localPosition.x) > T.GateW * .5f + .1f || Mathf.Abs(local.z) > .6f) continue;
                    float side = local.z >= 0f ? 1f : -1f;
                    actor.AddObstacleHit(transform.TransformDirection(new Vector3(0f, 1.2f, side * T.BeltPush)), T.BeltKnock);
                    Pushed++;
                }
            }
        }

        public void Preview(double time)
        {
            if (Application.isPlaying) return;
            for (int g = 0; g < gates.Length; g++)
                if (gates[g] != null) gates[g].enabled = !T.GateOpen(line, g, time);
            PosePicture(time);
        }

        void LateUpdate() => PosePicture(ObstacleClock.Now);

        public void PosePicture(double time)
        {
            var xs = T.GatesX(line);
            for (int g = 0; g < xs.Length && g < gates.Length; g++)
            {
                float k = T.Belt(line, g, time), x0 = xs[g] - T.GateW * .5f + T.PostD * .5f, w = (T.GateW - T.PostD) * k;
                for (int b = 0; b < 2; b++)
                {
                    var belt = g * 2 + b < belts.Length ? belts[g * 2 + b] : null;
                    if (belt == null) continue;
                    belt.gameObject.SetActive(k > .02f);
                    belt.localPosition = new Vector3(x0 + w * .5f, belt.localPosition.y, belt.localPosition.z);
                    belt.localScale = new Vector3(Mathf.Max(.02f, w), belt.localScale.y, belt.localScale.z);
                }
                int flag = T.Flag(line, g, time);
                for (int p = 0; p < 2; p++)
                {
                    var r = g * 2 + p < flags.Length ? flags[g * 2 + p] : null;
                    if (r == null) continue;
                    r.enabled = flag != 0;
                    var m = flag == 1 ? green : red;
                    if (flag != 0 && m != null) r.sharedMaterial = m;
                }
            }
        }
    }

    // The number board over the counter: its hand ticks round once a click of the belt queue (a picture).
    public sealed class NumberBoard : MonoBehaviour, ICabinetPicture
    {
        [SerializeField] Transform hand;

        public void Configure(Transform boardHand) => hand = boardHand;

        void LateUpdate() => PosePicture(ObstacleClock.Now);

        public void PosePicture(double time)
        {
            if (hand == null) return;
            long n = T.Click(time);
            float flick = T.Ease((float)((time - n * (double)T.Step) / .15));
            hand.localRotation = Quaternion.Euler(0f, 0f, -30f * (T.Wrap(n, 12) - 1 + flick));
        }
    }

    // ② One counter hatch: the shutter (this body) slides up in front of the hole on the clock, lifted by its rod from its
    //    cam; as it drops it knocks whoever is in the hole back out into the yard (once a drop). This object is the shutter
    //    shut, on the yard face of the counter wall.
    public sealed class CounterHatch : RampartMover, ICabinetPicture
    {
        [SerializeField] int index;
        [SerializeField] Transform cam, rod;
        [SerializeField] Vector3 hole;          // the hole's middle (this object's parent's frame)
        [SerializeField] float rodTop;          // the cam's height (the rod hangs from it)

        readonly HashSet<ImportedObstacleActor> knocked = new HashSet<ImportedObstacleActor>();
        long knockedRound = long.MinValue;

        public int Index => index;
        public int Knocked { get; private set; }

        public void Configure(int i, Transform camPicture, Transform rodPicture, Vector3 holeMiddle, float camHeight)
        {
            index = i;
            cam = camPicture;
            rod = rodPicture;
            hole = holeMiddle;
            rodTop = camHeight;
        }

        protected override void Local(double time, out Vector3 offset, out Quaternion turn)
        {
            offset = new Vector3(0f, T.HatchH * T.HatchLift(index, time), 0f);
            turn = Quaternion.identity;
        }

        protected override void FixedUpdate()
        {
            base.FixedUpdate();
            if (!ObstacleClock.Authority) return;
            double now = ObstacleClock.Now + phase;
            if (!T.HatchDropping(index, now)) return;
            long round = T.HatchRound(index, now);
            if (round != knockedRound) { knocked.Clear(); knockedRound = round; }
            var parent = transform.parent;
            Vector3 centre = parent.TransformPoint(hole), half = new Vector3(T.HatchW * .5f + .1f, T.HatchH * .5f + .2f, .8f);
            foreach (var actor in CabinetReach.Actors(centre, half, parent.rotation))
            {
                if (!actor.CanReceiveObstacle || !knocked.Add(actor)) continue;
                actor.AddObstacleHit(parent.TransformDirection(new Vector3(0f, 1f, -T.HatchPush)), T.HatchKnock);
                Knocked++;
            }
        }

        void LateUpdate() => PosePicture(ObstacleClock.Now + phase);

        public void PosePicture(double time)
        {
            if (cam != null) cam.localRotation = Quaternion.Euler(T.Shaft(time - T.HatchPhase(index)), 0f, 0f);
            if (rod == null) return;
            // The shutter's top edge (this object is its middle; Preview moves it in Edit mode too).
            float top = Mathf.Min(transform.localPosition.y + T.HatchH * .5f + .05f, rodTop - .2f);
            rod.localPosition = new Vector3(rod.localPosition.x, (top + rodTop) * .5f, rod.localPosition.z);
            rod.localScale = new Vector3(rod.localScale.x, rodTop - top, rod.localScale.z);
        }
    }

    // ③ A sorting flip board: the turntable (this body, turning about y on the clock) with the sprung board on it. At each
    //    snap whoever stands on the board is flung along its facing: forward onto the next aisle's spot (the loft board:
    //    onto the registry loft), back into the re-sort bin. The board's arrow is green while the next snap flings forward,
    //    red while it flings back. This object is the turntable's middle on the floor, its forward along local +z.
    public sealed class FlipBoard : RampartMover, ICabinetPicture
    {
        [SerializeField] int index;
        [SerializeField] Transform flap;
        [SerializeField] Renderer[] arrows = new Renderer[0];
        [SerializeField] Material green, red;
        [SerializeField] Vector3 land, bin;     // the forward landing and the bin's middle (this object's parent's frame)
        [SerializeField] float top;             // the forward arc's top (parent's frame)

        long flungKey = long.MinValue;

        public int Index => index;
        public int FlungOn { get; private set; }
        public int FlungBack { get; private set; }
        public event Action<Vector3, bool> Flung;

        public void Configure(int i, Transform flapPicture, Renderer[] arrowPictures, Material greenArrow, Material redArrow, Vector3 landing, Vector3 binMiddle, float arcTop)
        {
            index = i;
            flap = flapPicture;
            arrows = arrowPictures;
            green = greenArrow;
            red = redArrow;
            land = landing;
            bin = binMiddle;
            top = arcTop;
        }

        protected override void Local(double time, out Vector3 offset, out Quaternion turn)
        {
            offset = Vector3.zero;
            turn = Quaternion.AngleAxis(T.FlipYaw(index, time), Vector3.up);
        }

        protected override void FixedUpdate()
        {
            base.FixedUpdate();
            if (!ObstacleClock.Authority) return;
            double now = ObstacleClock.Now + phase;
            double at = T.LastSnap(index, now, out long key, out bool forward);
            if (key == flungKey || now - at > T.SnapWindow) return;
            flungKey = key;
            var parent = transform.parent;
            float gravity = -Physics.gravity.y;
            Vector3 centre = transform.position + Vector3.up * (T.BoardTop + .9f), half = new Vector3(T.BoardW * .5f + .1f, 1.1f, T.BoardD * .5f + .1f);
            foreach (var who in CabinetReach.Launchables(centre, half, transform.rotation))
            {
                Vector3 from = who.LaunchFrom, local = transform.InverseTransformPoint(from);
                if (Mathf.Abs(local.x) > T.BoardW * .5f + .1f || Mathf.Abs(local.z) > T.BoardD * .5f + .1f) continue;
                if (local.y < T.BoardTop - .25f || local.y > T.BoardTop + 1.2f) continue;
                // Across the board the throw keeps its side; along it everyone goes to the same spot.
                Vector3 side = transform.right * local.x;
                Vector3 to = parent.TransformPoint(forward ? land : bin) + side * (forward ? 1f : .6f);
                // (the back fling's top is over the board's own floor: the boards stand on the fan's steps, R1126)
                float apex = parent.TransformPoint(new Vector3(0f, forward ? top : bin.y + T.BackTop, 0f)).y;
                float rise = to.y - from.y, clear = Mathf.Max(.2f, apex - from.y - Mathf.Max(rise, 0f));
                who.Launch(LaunchPad.ArcVelocity(from, to, clear, gravity));
                if (forward) FlungOn++; else FlungBack++;
                Flung?.Invoke(from, forward);
            }
        }

        void LateUpdate() => PosePicture(ObstacleClock.Now + phase);

        public void PosePicture(double time)
        {
            var m = T.FlipNextForward(index, time) ? green : red;
            foreach (var r in arrows)
                if (r != null && m != null) r.sharedMaterial = m;
            if (flap == null) return;
            double since = time - T.LastSnap(index, time, out _, out _);
            float lift = since < .08 ? T.Ease((float)(since / .08)) : since < .6 ? 1f - T.Ease((float)((since - .08) / .52)) : 0f;
            flap.localRotation = Quaternion.Euler(-55f * lift, 0f, 0f);
        }
    }

    // ④ The ink cart, its fresh ink and the slip: the cart (a picture) runs along its rail on the clock and tips at the wall
    //    end; the floor under the rail shows fresh ink where the cart passed less than InkDry ago, and whoever stands on fresh
    //    ink (within InkHalf of the rail) is made slippery (ISlipReceiver: the skills' 미끌미끌, never over a skill's
    //    hindrance). This object sits at the cabinet's origin (its frame).
    public sealed class InkCart : MonoBehaviour, ICabinetPicture
    {
        [SerializeField] Transform cart, tank;
        [SerializeField] Renderer[] patches = new Renderer[0];   // [k]: the floor under the rail from k to k + 1 m along it
        [SerializeField] Vector3 floorMin, floorMax;             // the scriptorium's floor (this object's frame) where the ink lies

        float nextLook;

        public int Slips { get; private set; }
        public int Patches => patches.Length;

        public void Configure(Transform cartPicture, Transform tankPicture, Renderer[] inkPatches, Vector3 scriptoriumMin, Vector3 scriptoriumMax)
        {
            cart = cartPicture;
            tank = tankPicture;
            patches = inkPatches;
            floorMin = scriptoriumMin;
            floorMax = scriptoriumMax;
        }

        void FixedUpdate()
        {
            if (!ObstacleClock.Authority || Time.time < nextLook) return;
            nextLook = Time.time + .1f;
            double now = ObstacleClock.Now;
            Vector3 centre = transform.TransformPoint((floorMin + floorMax) * .5f), half = (floorMax - floorMin) * .5f;
            foreach (var driver in CabinetReach.Drivers(centre, half, transform.rotation))
            {
                Vector3 feet = transform.InverseTransformPoint(CabinetReach.Feet(driver));
                if (feet.y > floorMin.y + .6f) continue;   // in the air, on a desk
                float s = T.RailNearest(new Vector2(feet.x, feet.z), out float off);
                if (off > T.InkHalf || !T.Wet(s, now)) continue;
                var slip = (driver as Component)?.GetComponentInParent<ISlipReceiver>();
                if (slip != null && slip.Slip(T.SlipS)) Slips++;
            }
        }

        void LateUpdate() => PosePicture(ObstacleClock.Now);

        public void PosePicture(double time)
        {
            if (cart != null)
            {
                float s = T.Cart(time, out float tip);
                Vector2 p = T.RailPoint(s, out Vector2 along);
                cart.localPosition = new Vector3(p.x, T.RailY, p.y);
                cart.localRotation = Quaternion.LookRotation(new Vector3(along.x, 0f, along.y), Vector3.up);
                if (tank != null) tank.localRotation = Quaternion.Euler(70f * tip, 0f, 0f);
            }
            for (int k = 0; k < patches.Length; k++)
                if (patches[k] != null) patches[k].enabled = T.Wet(Mathf.Min(k + .5f, T.InkLen), time);
        }
    }

    // ④ The scriptorium loft's wall: six columns of boards, each held (orange) until a splash inks it, then not (its
    //    NoClimbSurface switched on) until the blotter has been down it. A splash knocks whoever hangs on an inked column off
    //    it (once). The blotter is a picture. This object sits at the cabinet's origin.
    public sealed class LoftWall : MonoBehaviour, IRampartPreview, ICabinetPicture
    {
        [SerializeField] NoClimbSurface[] marks = new NoClimbSurface[0];
        [SerializeField] Renderer[] faces = new Renderer[0];
        [SerializeField] Material clean, inked;
        [SerializeField] Transform blotter;
        [SerializeField] float x0, z, y0, y1;   // the wall's west end, its face, its foot and top (this object's frame)

        long splashed = long.MinValue;

        public int Columns => marks.Length;
        public int Splashed { get; private set; }
        public bool Held(int column) => marks[column] != null && !marks[column].enabled;

        public void Configure(NoClimbSurface[] columnMarks, Renderer[] columnFaces, Material cleanBoards, Material inkedBoards, Transform blotterPicture,
                              float westEnd, float face, float foot, float topEdge)
        {
            marks = columnMarks;
            faces = columnFaces;
            clean = cleanBoards;
            inked = inkedBoards;
            blotter = blotterPicture;
            x0 = westEnd;
            z = face;
            y0 = foot;
            y1 = topEdge;
        }

        void FixedUpdate()
        {
            double now = ObstacleClock.Now;
            for (int c = 0; c < marks.Length; c++)
                if (marks[c] != null) marks[c].enabled = T.Inked(c, now);
            if (!ObstacleClock.Authority) return;
            long n = T.SplashNo(now);
            if (n == splashed || now - T.SplashAt(n) > .3) return;
            splashed = n;
            for (int c = 0; c < marks.Length; c++)
            {
                if (!T.Inked(c, now)) continue;
                Vector3 centre = transform.TransformPoint(new Vector3(x0 + (c + .5f) * T.ColW, (y0 + y1) * .5f, z - .7f));
                foreach (var driver in CabinetReach.Drivers(centre, new Vector3(T.ColW * .5f, (y1 - y0) * .5f, .8f), transform.rotation))
                {
                    var feet = transform.InverseTransformPoint(CabinetReach.Feet(driver));
                    if (feet.y < y0 + .3f) continue;   // standing at the foot: not on the wall
                    var hits = (driver as Component)?.GetComponentInParent<IHitReceiver>();
                    if (hits == null) continue;
                    hits.ApplyHit(transform.TransformDirection(new Vector3(0f, -.5f, -T.SplashPush)), T.SplashKnock, 0f, true);
                    Splashed++;
                }
            }
        }

        public void Preview(double time)
        {
            if (Application.isPlaying) return;
            for (int c = 0; c < marks.Length; c++)
                if (marks[c] != null) marks[c].enabled = T.Inked(c, time);
            PosePicture(time);
        }

        void LateUpdate() => PosePicture(ObstacleClock.Now);

        public void PosePicture(double time)
        {
            for (int c = 0; c < faces.Length; c++)
            {
                var m = T.Inked(c, time) ? inked : clean;
                if (faces[c] != null && m != null) faces[c].sharedMaterial = m;
            }
            if (blotter == null) return;
            int col = T.Blotting(time, out float k);
            // Parked over the wall's middle (both ends are walled in); down a column while it blots it.
            float x = col < 0 ? x0 + T.WallCols * T.ColW * .5f : x0 + (col + .5f) * T.ColW;
            float y = col < 0 ? y1 + 1.2f : Mathf.Lerp(y1 - .4f, y0 + .5f, k);
            blotter.localPosition = new Vector3(x, y, z - .25f);
        }
    }

    // ⑤ A notice-scroll reel's bottom rod (this body: grab only), let down into the gallery and wound up on the clock; its
    //    scroll (a picture) hangs from the reel to the rod. Whoever hangs on the rod when it reaches the top is swung onto the
    //    ministers' bench (once a turn). This object is the rod at the top.
    public sealed class NoticeReel : RampartMover, ICabinetPicture
    {
        [SerializeField] int index;
        [SerializeField] Transform scroll;
        [SerializeField] Renderer[] ratchet = new Renderer[0];
        [SerializeField] Material rest, warn;
        [SerializeField] float reelY, landY, landZ;   // the reel's drum and the bench's landing (this object's parent's frame)

        Rigidbody body;
        long thrownRound = long.MinValue;

        public int Index => index;
        public int Riders { get; private set; }
        public int Thrown { get; private set; }
        public Rigidbody Body => body != null ? body : GetComponent<Rigidbody>();

        public void Configure(int i, Transform scrollPicture, Renderer[] ratchetPictures, Material restMaterial, Material warnMaterial, float drumY, float benchY, float benchZ)
        {
            index = i;
            scroll = scrollPicture;
            ratchet = ratchetPictures;
            rest = restMaterial;
            warn = warnMaterial;
            reelY = drumY;
            landY = benchY;
            landZ = benchZ;
        }

        protected override void Awake()
        {
            base.Awake();
            body = GetComponent<Rigidbody>();
        }

        protected override void Local(double time, out Vector3 offset, out Quaternion turn)
        {
            offset = new Vector3(0f, T.Rod(index, time) - T.ReelTop, 0f);
            turn = Quaternion.identity;
        }

        protected override void FixedUpdate()
        {
            base.FixedUpdate();
            if (!ObstacleClock.Authority || body == null) return;
            double now = ObstacleClock.Now + phase;
            bool top = T.RodAtTop(index, now);
            long round = T.ReelRound(index, now);
            Riders = 0;
            var parent = transform.parent;
            float gravity = -Physics.gravity.y;
            foreach (var driver in YardKit.CharactersNear(transform.position, T.RodReach))
            {
                if (YardKit.GripOn(driver, body) == null) continue;
                Riders++;
                if (!top || round == thrownRound) continue;
                var who = (driver as Component)?.GetComponentInParent<ILaunchable>();
                if (who == null) continue;
                Vector3 from = who.LaunchFrom, local = parent.InverseTransformPoint(transform.position);
                Vector3 to = parent.TransformPoint(new Vector3(local.x, landY, landZ));
                who.Launch(LaunchPad.ArcVelocity(from, to, T.ThrowClear, gravity));
                Thrown++;
            }
            if (top) thrownRound = round;
        }

        void LateUpdate() => PosePicture(ObstacleClock.Now + phase);

        // The ratchet goes red while the rod is low enough to catch; the scroll hangs from the drum to the rod.
        public void PosePicture(double time)
        {
            var m = T.Rod(index, time) <= 2f ? warn : rest;
            foreach (var r in ratchet)
                if (r != null && m != null) r.sharedMaterial = m;
            if (scroll == null) return;
            float rodY = transform.localPosition.y;   // (Preview moves it in Edit mode too)
            scroll.localPosition = new Vector3(scroll.localPosition.x, (reelY + rodY) * .5f, scroll.localPosition.z);
            scroll.localScale = new Vector3(scroll.localScale.x, Mathf.Max(.05f, reelY - rodY), scroll.localScale.z);
        }
    }
}
