using System;
using System.Collections.Generic;
using ChessFight.Gameplay;
using ChessFight.ProtectKing;
using UnityEngine;
using B = ChessFight.PawnRush.RoyalKitchenBuilder;
using T = ChessFight.PawnRush.RoyalKitchenTimes;

namespace ChessFight.PawnRush
{
    // The royal kitchen's clocked devices (왕궁 주방, R1067 design v0.1, R1069 grey box): the plate racks, the turning pot
    // drums and their brushes, the pump handle, the choppers' knives, the boards carried to the pots and the tossing pans.
    // Every one is a pure function of the shared obstacle clock (RoyalKitchenTimes, the C# twin of
    // ArtSource/PawnRush/RoyalKitchen/royal_kitchen_layout.py); nothing here is sent. The loose roasts on the mantel are
    // state, not clock: RoyalKitchenRoasts.cs. The movers reuse the rooks' rampart walk's base (RampartMover: built at a
    // reference pose, `Local` gives the offset at a time, `Preview` poses it in Edit mode).
    //
    // Everything is in the kitchen's frame: x east, y up from the kitchen floor, z north, metres, seconds (the section's
    // frame is 10 m lower - RoyalKitchenBuilder builds it all under a child at y -10).

    public static class RoyalKitchenTimes
    {
        public static double Mod(double a, double n) { double r = a % n; return r < 0.0 ? r + n : r; }
        public static float Ease(float k) { k = Mathf.Clamp01(k); return k * k * (3f - 2f * k); }

        // ① The plate racks: the front edge of each of the dresser's three tiers, plates (1.35 m) standing 0.3 m apart. The
        //    plate washer takes a handful (1.5 m) out of one of the row's two gap places at a time: open 2.4 s, the wet plates
        //    held dripping over it 0.6 s (the warning), then they come down into it (0.25 s - whoever stands there is pushed
        //    back onto the tier) while the other place opens. The rows 2 s apart.
        public static readonly float[] RackZ = { 12f, 16f, 20f };
        public static readonly float[] GapX = { -32.5f, -29.5f };
        public static readonly float[] RackAt = { 0f, 2f, 4f };
        public const float Plate = 1.35f, Slot = .3f, GapW = 1.5f, RackCycle = 6f, RackOpen = 2.4f, RackWarn = .6f, RackDrop = .25f;

        // Gap place `gap` of row `row`: 0 shut, 1 open (the dry plates taken), 2 the wet plates held over it, 3 coming down.
        public static int RackGap(int row, int gap, double t)
        {
            float u = (float)Mod(t - RackAt[row], RackCycle), half = RackCycle * .5f;
            int open = u < half ? 0 : 1;
            float v = u - open * half;
            if (gap == open) return v < RackOpen ? 1 : 2;
            return v < RackDrop ? 3 : 0;
        }

        // Which half-cycle it is: the wet plates come down once in each.
        public static long RackHalf(int row, double t) => (long)Math.Floor((t - RackAt[row]) / (RackCycle * .5));

        // ② The pot drums: five steamer bodies (copper drums open at both ends, 5 m across and long, 1.5 m apart) on their
        //    sides on a roller cradle along the scullery lane, the inside bottom 0.4 m over the floor. The scrubber cranks
        //    them: the inside surface runs sideways at 1.5 m/s, east for 7 s, then west; at the end of each 7 s the crank
        //    changes hands (0.8 s, the warning) and they stop 0.6 s.
        public const int Drums = 5;
        public const float DrumD = 5f, DrumL = 5f, DrumGap = 1.5f, DrumZ0 = 24f, DrumFloor = .4f, DrumX = -31f, Shell = .2f;
        public const float RollV = 1.5f, RollHalf = 7f, RollWarn = .8f, RollStop = .6f;
        public static float DrumY => DrumFloor + DrumD * .5f;                   // the drums' axis: 2.9
        public static float DrumStart(int i) => DrumZ0 + i * (DrumL + DrumGap);  // the south mouth of drum i
        public static float GapZ(int k) => DrumStart(k) + DrumL + DrumGap * .5f; // the middle of the gap north of drum k

        // +1 the inside bottom runs east, -1 west, 0 stopped (the crank changing hands).
        public static float DrumSpin(double t)
        {
            double u = Mod(t, 2.0 * RollHalf);
            float sign = u < RollHalf ? 1f : -1f;
            return Mod(u, RollHalf) > RollHalf - RollStop ? 0f : sign;
        }

        public static bool DrumWarn(double t)
        {
            double v = Mod(t, RollHalf);
            return v > RollHalf - RollStop - RollWarn && v <= RollHalf - RollStop;
        }

        // The drums' turn in degrees about +z at `t` (the bands' picture): what DrumSpin integrates to.
        public static float DrumTurn(double t)
        {
            float u = (float)Mod(t, 2.0 * RollHalf), run = RollHalf - RollStop;
            float s = u < RollHalf ? Mathf.Min(u, run) : run - Mathf.Min(u - RollHalf, run);
            return s * RollV / (DrumD * .5f) * Mathf.Rad2Deg;
        }

        //    The brush: the scrubber pushes a long brush in through one gap at a time (the order 2, 4, 1, 3 from the south) and
        //    scrubs 4 m into the drum south of it - towards whoever comes up the tunnel - and back (1.2 s each). Its head is
        //    0.5 m high: hopped over, or waited for in another gap. Between strokes the brush is drawn out east over the
        //    partition (0.5 s each way) and parked.
        public static readonly int[] BrushOrder = { 1, 3, 0, 2 };
        public const float BrushIn = 1.2f, BrushOut = 1.2f, BrushReach = 4f, BrushH = .5f, BrushW = 2.4f, BrushSide = .5f, BrushAway = 6f;
        public const float BrushSlot = BrushIn + BrushOut, BrushCycle = 4f * BrushSlot;
        public const float BrushOver = 4.6f, BrushRise = 1.2f;   // drawn out, the head goes up over the screen (4.4 m) in its first 1.2 m aside

        // Brush k (the one for gap k): 0 parked east, 1 coming in through the gap, 2 scrubbing in (towards the pawns),
        // 3 drawing back, 4 going out east. `depth` m south of the gap, `aside` m east of the lane's middle.
        public static int Brush(int k, double t, out float depth, out float aside)
        {
            float u = (float)Mod(t - Array.IndexOf(BrushOrder, k) * BrushSlot, BrushCycle);
            depth = 0f;
            aside = BrushAway;
            if (u < BrushIn) { depth = Ease(u / BrushIn) * BrushReach; aside = 0f; return 2; }
            if (u < BrushSlot) { depth = Ease(1f - (u - BrushIn) / BrushOut) * BrushReach; aside = 0f; return 3; }
            if (u < BrushSlot + BrushSide) { aside = Ease((u - BrushSlot) / BrushSide) * BrushAway; return 4; }
            if (u > BrushCycle - BrushSide) { aside = (1f - Ease((u - (BrushCycle - BrushSide)) / BrushSide)) * BrushAway; return 1; }
            return 0;
        }

        // Which stroke (coming in counts with the stroke it begins): each character is hit once a stroke.
        public static long BrushStroke(int k, double t) => (long)Math.Floor((t - Array.IndexOf(BrushOrder, k) * BrushSlot + BrushSide) / BrushCycle);

        // ②→③ The pump handle. R1069: the pump stands on the stone sink (x -36) and its handle's pivot reaches out over the
        //    lane, 6.8 m up at z 55; the handle (5.2 m) swings north from 64.7 degrees down (its end 2.1 m over the lane at
        //    z 57.2 - caught from a jump) up to level (6.8 m at z 60.2, just short of the worktable's front, z 61). At the
        //    top the handle knocks on its stop and throws whoever hangs on the ring north onto the worktable (the carriage
        //    yard's waterwheel's let-go push). v0.1's handle reached over the table: its riders, hanging under the ring, were
        //    dragged through the table's front edge. And it rises in 2 s, not 1 (1 s pulled a rider's hands at about 3.6 g:
        //    at most about 0.9 g now) - a stroke every 4.4 s.
        public static readonly Vector3 PumpPivot = new Vector3(DrumX, 6.8f, 55f);
        public const float HandleL = 5.2f, PumpLowDeg = -64.7f, RingW = 3f;
        public const float PumpLift = 2f, PumpTop = .6f, PumpDown = 1f, PumpLow = .8f, PumpCycle = PumpLift + PumpTop + PumpDown + PumpLow;
        public const float ThrowNorth = 4.5f, ThrowUp = 2.5f;

        // 0 .. 1: how far up the handle is.
        public static float PumpRaise(double t)
        {
            float u = (float)Mod(t, PumpCycle);
            if (u < PumpLift) return Ease(u / PumpLift);
            u -= PumpLift;
            if (u < PumpTop) return 1f;
            u -= PumpTop;
            if (u < PumpDown) return 1f - Ease(u / PumpDown);
            return 0f;
        }

        public static float PumpAngle(double t) => Mathf.Lerp(PumpLowDeg, 0f, PumpRaise(t));

        public static Vector3 HandleEnd(double t)
        {
            float a = PumpAngle(t) * Mathf.Deg2Rad;
            return PumpPivot + new Vector3(0f, HandleL * Mathf.Sin(a), HandleL * Mathf.Cos(a));
        }

        public static bool PumpAtTop(double t)
        {
            double u = Mod(t, PumpCycle);
            return u >= PumpLift && u < PumpLift + PumpTop;
        }

        public static long PumpStroke(double t) => (long)Math.Floor(t / PumpCycle);

        // ③ The choppers: four along the worktable's north side, each slicing a leek on the board lane - four strokes 0.45 s
        //    apart, each 0.6 m nearer the pawns (west), then a pause (1.8 s) while he sweeps the rings into the bowl and lifts
        //    the knife back to the start. Down 0.15 s a stroke; between strokes the blade's edge is 1.1 m over the board (a
        //    dive passes under it), in the pause 2.6 m (walked under).
        public static readonly float[] ChopX0 = { -20f, -8f, 4f, 16f };
        public static readonly float[] ChopAt = { 0f, .9f, 1.8f, 2.7f };
        public const int ChopN = 4;
        public const float ChopStep = .6f, ChopEvery = .45f, ChopPause = 1.8f, ChopBusy = ChopN * ChopEvery, ChopCycle = ChopBusy + ChopPause;
        public const float ChopBlade = 2.4f, ChopEdge = .35f, ChopDown = .15f, ChopFall = .06f, ChopUpH = 1.1f, ChopHighH = 2.6f, BladeH = 1.2f;

        // Knife i: 0 the pause, 1 a stroke coming down / down, 2 up between strokes; `x` the blade's, `h` its edge over the board.
        public static int Knife(int i, double t, out float x, out float h)
        {
            float u = (float)Mod(t - ChopAt[i], ChopCycle);
            if (u < ChopBusy)
            {
                int k = (int)(u / ChopEvery);
                float v = u - k * ChopEvery, xk = ChopX0[i] - k * ChopStep;
                if (v < ChopDown)
                {
                    x = xk;
                    h = v < ChopFall ? ChopUpH * (1f - Ease(v / ChopFall)) : 0f;
                    return 1;
                }
                float w = (v - ChopDown) / (ChopEvery - ChopDown);
                h = ChopUpH * Ease(w / .4f);
                x = k < ChopN - 1 ? xk - ChopStep * Ease((w - .3f) / .7f) : xk;
                return 2;
            }
            float p = (u - ChopBusy) / ChopPause, last = ChopX0[i] - (ChopN - 1) * ChopStep;
            h = p < .7f ? Mathf.Lerp(ChopUpH, ChopHighH, Ease(p / .3f)) : Mathf.Lerp(ChopHighH, ChopUpH, Ease((p - .7f) / .3f));
            x = Mathf.Lerp(last, ChopX0[i], Ease(p));
            return 0;
        }

        public static long KnifeStroke(int i, double t)
        {
            double u = t - ChopAt[i];
            long cycle = (long)Math.Floor(u / ChopCycle);
            return cycle * ChopN + (long)Math.Min(ChopN - 1, Math.Floor(Mod(u, ChopCycle) / ChopEvery));
        }

        // ③→④ The boards carried to the pot: two big boards (4 x 3 m) at the worktable's east end, each its chopper's; every
        //    cycle (the two half a cycle apart) he lifts his board with what is on it, carries it over the ash pit, holds it 1 m over the
        //    range's front strip (the time to jump off), raises it to his stock pot's rim and tips it in with the knife, and
        //    brings it back. R1069: the board turns to its own pot's z while it rises (v0.1 kept it at its own z, beside the
        //    pot for board 2); it lifts 1 m in 1 s and carries in 3.2 s (v0.1: 1.5 m in 0.6 s, 12.5 m in 1.4 s - about 3.9 g
        //    sideways and 2.5 g down, nobody would have stayed on; at most about 0.8 g now), so a board every 5.6 s. It is up
        //    at its height over the strip in the first half of the carry, before its east edge reaches the strip's rail.
        public static readonly float[] BoardZ = { 63f, 67f };
        public static readonly float[] BoardAt = { 0f, 5.6f };
        public static readonly Vector2 OverHob = new Vector2(36f, B.HobY + 1.3f);   // 0.3 m over the strip's rail and guard (1 m)
        public static readonly Vector2[] Pots = { new Vector2(44f, 60f), new Vector2(44f, 72f) };
        public const float BoardX = 23.5f, BoardW = 4f, BoardDepth = 3f, BoardThick = .3f, BoardLift = 1f, TipDeg = 45f, BoardDrift = .8f;   // over the strip it drifts 0.8 m east (v0.1: 1.5 m at a steady speed, a jolt)
        public const float PotR = 3.8f, PotRim = 12f;
        public static readonly float[] BoardSpans = { 2f, 1f, 3.2f, 1f, .8f, 1f, 2.2f };   // table, lift, carry, over, rise, tip, back
        public const float BoardCycle = 11.2f;

        // Board b: its phase (0 table .. 6 back), the middle of its bottom `at`, its tilt (degrees, east side down).
        public static int Board(int b, double t, out Vector3 at, out float tilt)
        {
            float u = (float)Mod(t - BoardAt[b], BoardCycle);
            int p = 0;
            while (p < BoardSpans.Length - 1 && u >= BoardSpans[p]) { u -= BoardSpans[p]; p++; }
            float k = Mathf.Clamp01(u / BoardSpans[p]), e = Ease(k);
            float x0 = BoardX, y0 = B.TableY, z0 = BoardZ[b], xp = Pots[b].x - PotR, yp = PotRim + .4f, zp = Pots[b].y;
            tilt = 0f;
            switch (p)
            {
                case 0: at = new Vector3(x0, y0, z0); break;
                case 1: at = new Vector3(x0, y0 + BoardLift * e, z0); break;
                case 2: at = new Vector3(Mathf.Lerp(x0, OverHob.x, e), Mathf.Lerp(y0 + BoardLift, OverHob.y, Ease(k * 2f)), z0); break;
                case 3: at = new Vector3(Mathf.Lerp(OverHob.x, OverHob.x + BoardDrift, e), OverHob.y, z0); break;
                case 4: at = new Vector3(Mathf.Lerp(OverHob.x + BoardDrift, xp, e), Mathf.Lerp(OverHob.y, yp, e), Mathf.Lerp(z0, zp, e)); break;
                case 5: at = new Vector3(xp, yp, zp); tilt = TipDeg * e; break;
                default:
                    at = new Vector3(Mathf.Lerp(xp, x0, e), Mathf.Lerp(yp, y0, e * e), Mathf.Lerp(zp, z0, e));   // high over the rail, then set down
                    tilt = TipDeg * (1f - Ease(k / .4f));
                    break;
            }
            return p;
        }

        public static long BoardRound(int b, double t) => (long)Math.Floor((t - BoardAt[b]) / BoardCycle);

        // ④ The pans: three wide pans (3.4 m, rim 0.6 m) on the range's front strip; the saucier tosses them in turn, one
        //    every 1.6 s (pan 1, 3, 2): it lifts and sizzles (0.5 s, the warning), then flicks (0.7 s) - whatever is in it goes
        //    up 3.5 m. R1069: 1 m further south than v0.1 (the last pan overlapped the firewood stack's first step).
        public static readonly float[] PanZ = { 77f, 82.5f, 88f };
        public static readonly int[] TossOrder = { 0, 2, 1 };
        public const float PanX = 36f, PanD = 3.4f, PanRim = .6f, TossEvery = 1.6f, TossWarn = .5f, Toss = .7f, TossH = 3.5f;
        public const float PanCycle = TossEvery * 3f;

        // Pan i: 0 still, 1 the warning, 2 the toss (`k` 0 .. 1 through it).
        public static int Pan(int i, double t, out float k)
        {
            float u = (float)Mod(t - Array.IndexOf(TossOrder, i) * TossEvery, PanCycle);
            k = 0f;
            if (u < TossWarn) { k = u / TossWarn; return 1; }
            if (u < TossWarn + Toss) { k = (u - TossWarn) / Toss; return 2; }
            return 0;
        }

        public static long PanToss(int i, double t) => (long)Math.Floor((t - Array.IndexOf(TossOrder, i) * TossEvery) / PanCycle);

        // ⑤ The loose roasts (RoyalKitchenRoasts): five spit racks cut into the mantel (6 m), two roasts each (5 m long, 2 m
        //    thick) on spits 0.7 m under the shelf, front (z 101) and back (z 103). One of each two is loose: once someone
        //    stands on its middle 2 m for 0.25 s it swings round its spit (0.4 s) and drops him into the smoke over the fire.
        public static readonly float[] RoastGapX0 = { 24f, 16f, 8f, 0f, -8f };   // each rack x0 .. x0 + RoastGap
        public static readonly float[] RoastLaneZ = { 101f, 103f };
        public const float RoastGap = 6f, Piece = 2f, RoastL = 5f, RoastD = 2f, SpitDrop = .7f;
        public const float RoastMid = 1f, RoastSettle = .25f, RoastFlip = .4f, RoastGone = 1f, RoastEnd = 1.5f;
        public static float SpitY => B.MantleY - SpitDrop;                       // 11.1
        public static float RoastTop => SpitY + RoastD * .5f;                    // 12.1
        public static float RoastX(int gap) => RoastGapX0[gap] + RoastGap * .5f;
        public const float SmokeTop = 8.8f, SmokeDelay = 3f, Respawn = 1.5f;
    }

    // What the pictures of a device look like at a clock time (the warnings): LateUpdate in Play, the edit-mode pictures of
    // RoyalKitchenValidation.
    public interface IKitchenPicture
    {
        void PosePicture(double time);
    }

    // ① The plate racks' handfuls: solid while the plates are in, gone while the washer has them; the wet handful is held
    //    over its place (red, the warning) and comes down into it - whoever stands in the gap then is pushed back onto the
    //    tier (once a half-cycle). This object sits at the kitchen's origin.
    public sealed class PlateRacks : MonoBehaviour, IRampartPreview, IKitchenPicture
    {
        [SerializeField] Collider[] handfuls = new Collider[0];     // [row * 2 + gap]
        [SerializeField] Transform[] pictures = new Transform[0];   // [row * 2 + gap]: the handful's plates, pivot at its place's foot
        [SerializeField] Renderer[] plates = new Renderer[0];       // every plate of the handfuls, 5 a handful
        [SerializeField] Material dry, wet;
        [SerializeField] float push = 4f, lift = 1f;

        readonly Collider[] near = new Collider[32];
        readonly HashSet<ImportedObstacleActor> pushed = new HashSet<ImportedObstacleActor>();
        long[] pushedHalf = new long[0];
        Vector3[] home = new Vector3[0];

        public int Count => handfuls.Length;
        public int Pushes { get; private set; }

        public void Configure(Collider[] handfulColliders, Transform[] handfulPictures, Renderer[] plateRenderers, Material dryPlates, Material wetPlates)
        {
            handfuls = handfulColliders;
            pictures = handfulPictures;
            plates = plateRenderers;
            dry = dryPlates;
            wet = wetPlates;
        }

        public int State(int k, double time) => T.RackGap(k / 2, k % 2, time);

        void FixedUpdate()
        {
            double now = ObstacleClock.Now;
            if (pushedHalf.Length != handfuls.Length)
            {
                pushedHalf = new long[handfuls.Length];
                for (int k = 0; k < pushedHalf.Length; k++) pushedHalf[k] = long.MinValue;
            }
            for (int k = 0; k < handfuls.Length; k++)
            {
                int s = State(k, now);
                if (handfuls[k] != null) handfuls[k].enabled = s == 0;
                if (!ObstacleClock.Authority || s != 3) continue;
                long half = T.RackHalf(k / 2, now);
                if (half == pushedHalf[k]) continue;
                pushedHalf[k] = half;
                Push(k);
            }
        }

        // The gap's place (its 1.35 m through the rack): pushed south, back onto the tier the pawn came from.
        void Push(int k)
        {
            int row = k / 2;
            float top = B.TierY[row], z1 = T.RackZ[row], z0 = z1 - T.Plate;
            Vector3 centre = new Vector3(T.GapX[k % 2], top + .9f, (z0 + z1) * .5f), half = new Vector3(T.GapW * .5f, .9f, T.Plate * .5f + .25f);
            int n = Physics.OverlapBoxNonAlloc(transform.TransformPoint(centre), half, near, transform.rotation, ~0, QueryTriggerInteraction.Ignore);
            Vector3 hit = transform.TransformDirection(new Vector3(0f, lift, -push));
            pushed.Clear();
            for (int i = 0; i < n; i++)
            {
                var actor = ImportedObstacleActor.Find(near[i]);
                if (actor == null || !actor.CanReceiveObstacle || !pushed.Add(actor)) continue;
                actor.AddObstacleHit(hit, 0f);
                Pushes++;
            }
        }

        void LateUpdate() => PosePicture(ObstacleClock.Now);

        public void Preview(double time)
        {
            for (int k = 0; k < handfuls.Length; k++)
                if (handfuls[k] != null) handfuls[k].enabled = State(k, time) == 0;
            PosePicture(time);
        }

        public void PosePicture(double time)
        {
            if (home.Length != pictures.Length)
            {
                home = new Vector3[pictures.Length];
                for (int k = 0; k < pictures.Length; k++) if (pictures[k] != null) home[k] = pictures[k].localPosition;
            }
            for (int k = 0; k < pictures.Length; k++)
            {
                if (pictures[k] == null) continue;
                int s = State(k, time);
                Vector3 at = home[k];
                if (s == 1) at += new Vector3(4f, 3.5f, 0f);                     // in the washer's hand, away over the screen
                else if (s == 2) at += new Vector3(0f, 1.6f + .05f * Mathf.Sin((float)time * 30f + k), 0f);
                else if (s == 3)
                {
                    float u = (float)T.Mod(time - T.RackAt[k / 2], T.RackCycle * .5);
                    at += new Vector3(0f, 1.6f * (1f - T.Ease(u / T.RackDrop)), 0f);
                }
                pictures[k].localPosition = at;
                var m = s == 2 || s == 3 ? wet : dry;
                for (int p = k * 5; p < k * 5 + 5 && p < plates.Length; p++)
                    if (plates[p] != null && m != null) plates[p].sharedMaterial = m;
            }
        }
    }

    // ② A pot drum: a copper shell that does not move (its colliders are a ring of boxes) but says its inside turns
    //    (IMovingSurface, the cargo belt's way), so a pawn standing in it is carried sideways at the inside surface's speed;
    //    its bands (a picture) turn with the clock. This object is the drum's axis, at its middle; local z along it.
    public sealed class KitchenDrum : MonoBehaviour, IMovingSurface, IRampartPreview, IKitchenPicture
    {
        [SerializeField] Transform bands;
        [SerializeField] Renderer crank;
        [SerializeField] Material rest, warn;
        [SerializeField] float radius = T.DrumD * .5f, length = T.DrumL;

        // Only on the inside face (within 0.5 m of it, between the mouths): the shell's outside and ends stand still.
        public Vector3 PointVelocity(Vector3 worldPoint)
        {
            var p = transform.InverseTransformPoint(worldPoint);
            if (Mathf.Abs(p.z) > length * .5f + .05f) return Vector3.zero;
            float r = new Vector2(p.x, p.y).magnitude;
            if (r < radius - .5f || r > radius + T.Shell + .05f) return Vector3.zero;
            float w = T.DrumSpin(ObstacleClock.Now) * T.RollV / radius;   // about +z: the bottom runs +x
            return transform.TransformDirection(new Vector3(-p.y * w, p.x * w, 0f));
        }

        public Quaternion DeltaRotation => Quaternion.identity;

        public void Configure(Transform turningBands, Renderer crankPicture, Material restMaterial, Material warnMaterial)
        {
            bands = turningBands;
            crank = crankPicture;
            rest = restMaterial;
            warn = warnMaterial;
        }

        void LateUpdate() => PosePicture(ObstacleClock.Now);

        public void Preview(double time) => PosePicture(time);

        public void PosePicture(double time)
        {
            if (bands != null) bands.localRotation = Quaternion.AngleAxis(T.DrumTurn(time), Vector3.forward);
            var m = T.DrumWarn(time) || T.DrumSpin(time) == 0f ? warn : rest;
            if (crank != null && m != null) crank.sharedMaterial = m;
        }
    }

    // ② The scrubber's brush for one gap: comes in from the east through the gap, scrubs 4 m south into the drum - its head
    //    knocks down whoever it meets on the way in (once a stroke; coming in through the gap it only pushes west) - draws
    //    back and goes out east. This object is the head's place in the gap.
    public sealed class DrumBrush : RampartMover, IKitchenPicture
    {
        [SerializeField] int gap;
        [SerializeField] Collider head;
        [SerializeField] float push = 3.5f, lift = 1f, knockdown = 1f, nudge = 2.5f;

        readonly Collider[] near = new Collider[32];
        readonly HashSet<ImportedObstacleActor> struck = new HashSet<ImportedObstacleActor>();
        long struckStroke = long.MinValue;

        public int Gap => gap;
        public int Hits { get; private set; }

        public void Configure(int gapIndex, Collider headCollider)
        {
            gap = gapIndex;
            head = headCollider;
        }

        protected override void Local(double time, out Vector3 offset, out Quaternion turn)
        {
            T.Brush(gap, time, out float depth, out float aside);
            offset = new Vector3(aside, T.BrushOver * T.Ease(aside / T.BrushRise), -depth);   // up over the screen as it goes aside
            turn = Quaternion.identity;
        }

        protected override void FixedUpdate()
        {
            base.FixedUpdate();
            if (!ObstacleClock.Authority || head == null) return;
            double now = ObstacleClock.Now + phase;
            int s = T.Brush(gap, now, out _, out _);
            if (s != 1 && s != 2) return;
            long k = T.BrushStroke(gap, now);
            if (k != struckStroke) { struck.Clear(); struckStroke = k; }
            var box = head.bounds;
            int n = Physics.OverlapBoxNonAlloc(box.center, box.extents + new Vector3(.1f, .4f, .15f), near, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);
            Vector3 hit = StartRotation * (s == 2 ? new Vector3(0f, lift, -push) : new Vector3(-nudge, .5f, 0f));
            for (int i = 0; i < n; i++)
            {
                var actor = ImportedObstacleActor.Find(near[i]);
                if (actor == null || !actor.CanReceiveObstacle || !struck.Add(actor)) continue;
                actor.AddObstacleHit(hit, s == 2 ? knockdown : 0f);
                Hits++;
            }
        }

        void LateUpdate() => PosePicture(ObstacleClock.Now + phase);

        public void PosePicture(double time) { }
    }

    // ②→③ The pump handle: turns about its pivot (this object; local +z along the handle, built level) on the clock. Its
    //    ring (GrabOnlySurface) is held with the grab button - the hand's joint hangs on this body and is carried up. At the
    //    top it knocks on its stop: whoever holds the ring is let go and thrown north onto the worktable, once a stroke.
    public sealed class PumpHandle : RampartMover, IKitchenPicture
    {
        [SerializeField] Transform ring;
        [SerializeField] Renderer[] hands = new Renderer[0];
        [SerializeField] Material rest, warn;

        Rigidbody body;
        long thrownStroke = long.MinValue;

        public int Riders { get; private set; }
        public int Thrown { get; private set; }
        public Rigidbody Body => body != null ? body : GetComponent<Rigidbody>();

        public void Configure(Transform ringOnTheEnd, Renderer[] pumpHands, Material restMaterial, Material warnMaterial)
        {
            ring = ringOnTheEnd;
            hands = pumpHands;
            rest = restMaterial;
            warn = warnMaterial;
        }

        protected override void Awake()
        {
            base.Awake();
            body = GetComponent<Rigidbody>();
        }

        protected override void Local(double time, out Vector3 offset, out Quaternion turn)
        {
            offset = Vector3.zero;
            turn = Quaternion.AngleAxis(-T.PumpAngle(time), Vector3.right);
        }

        protected override void FixedUpdate()
        {
            base.FixedUpdate();
            if (!ObstacleClock.Authority || ring == null || body == null) return;
            double now = ObstacleClock.Now + phase;
            Riders = 0;
            bool top = T.PumpAtTop(now);
            long stroke = T.PumpStroke(now);
            Vector3 hit = StartRotation * new Vector3(0f, T.ThrowUp, T.ThrowNorth);
            foreach (var driver in YardKit.CharactersNear(ring.position, T.RingW))
            {
                if (YardKit.GripOn(driver, body) == null) continue;
                Riders++;
                if (!top || stroke == thrownStroke) continue;
                var hits = (driver as Component)?.GetComponentInParent<IHitReceiver>();
                if (hits == null) continue;
                hits.ApplyHit(hit, 0f, 0f, true);
                Thrown++;
            }
            if (top) thrownStroke = stroke;
        }

        void LateUpdate() => PosePicture(ObstacleClock.Now + phase);

        // The pump hand's hands go red as the handle is about to come down to the lane (the last 0.6 s of its fall and while
        // it is low: the time to catch the ring).
        public void PosePicture(double time)
        {
            float u = (float)T.Mod(time, T.PumpCycle);
            bool low = u >= T.PumpLift + T.PumpTop + T.PumpDown - .6f;
            var m = low ? warn : rest;
            foreach (var r in hands)
                if (r != null && m != null) r.sharedMaterial = m;
        }
    }

    // ③ A chopper's knife: the blade slices down the board lane on the clock (RoyalKitchenTimes.Knife) - each stroke knocks
    //    down whoever is under it (once a stroke) - and between strokes hangs 1.1 m over the board (a bar to dive under).
    //    This object is the blade's foot at its first stroke, on the board.
    public sealed class ChopperKnife : RampartMover, IKitchenPicture
    {
        [SerializeField] int index;
        [SerializeField] Renderer[] arm = new Renderer[0];
        [SerializeField] Material rest, warn;
        [SerializeField] float push = 3f, lift = 1.5f, knockdown = 1.2f;

        readonly Collider[] near = new Collider[32];
        readonly HashSet<ImportedObstacleActor> struck = new HashSet<ImportedObstacleActor>();
        long struckStroke = long.MinValue;

        public int Index => index;
        public int Hits { get; private set; }

        public void Configure(int i, Renderer[] armPictures, Material restMaterial, Material warnMaterial)
        {
            index = i;
            arm = armPictures;
            rest = restMaterial;
            warn = warnMaterial;
        }

        public Vector2 Blade(double time) { T.Knife(index, time, out float x, out float h); return new Vector2(x, h); }

        protected override void Local(double time, out Vector3 offset, out Quaternion turn)
        {
            T.Knife(index, time, out float x, out float h);
            offset = new Vector3(x - T.ChopX0[index], h, 0f);
            turn = Quaternion.identity;
        }

        protected override void FixedUpdate()
        {
            base.FixedUpdate();
            if (!ObstacleClock.Authority) return;
            double now = ObstacleClock.Now + phase;
            if (T.Knife(index, now, out float x, out float h) != 1 || h > .35f) return;
            long k = T.KnifeStroke(index, now);
            if (k != struckStroke) { struck.Clear(); struckStroke = k; }
            Vector3 local = new Vector3(x - T.ChopX0[index], .9f, 0f);
            Vector3 centre = StartPosition + StartRotation * local, half = new Vector3(T.ChopEdge, .9f, T.ChopBlade * .5f + .1f);
            int n = Physics.OverlapBoxNonAlloc(centre, half, near, StartRotation, ~0, QueryTriggerInteraction.Ignore);
            Vector3 hit = StartRotation * new Vector3(-push, lift, 0f);
            for (int i = 0; i < n; i++)
            {
                var actor = ImportedObstacleActor.Find(near[i]);
                if (actor == null || !actor.CanReceiveObstacle || !struck.Add(actor)) continue;
                actor.AddObstacleHit(hit, knockdown);
                Hits++;
            }
        }

        void LateUpdate() => PosePicture(ObstacleClock.Now + phase);

        // The arm and handle go red while the knife is slicing (the strokes); back to wood in the pause.
        public void PosePicture(double time)
        {
            var m = T.Knife(index, time, out _, out _) == 0 ? rest : warn;
            foreach (var r in arm)
                if (r != null && m != null) r.sharedMaterial = m;
        }
    }

    // ③→④ A board carried to the pot: follows RoyalKitchenTimes.Board; whoever stands on it is carried (one kinematic body).
    //    As it tips into the pot, whoever is still on it goes in with the leeks (once a round). This object is the middle of
    //    the board's bottom at the table.
    public sealed class CarryBoard : RampartMover, IKitchenPicture
    {
        [SerializeField] int index;
        [SerializeField] Renderer[] hands = new Renderer[0];
        [SerializeField] Material rest, warn;
        [SerializeField] float push = 4f, lift = 2f, knockdown = 1f;

        readonly Collider[] near = new Collider[48];
        readonly HashSet<ImportedObstacleActor> tipped = new HashSet<ImportedObstacleActor>();
        long tippedRound = long.MinValue;

        public int Index => index;
        public int Tipped { get; private set; }

        public void Configure(int i, Renderer[] cookHands, Material restMaterial, Material warnMaterial)
        {
            index = i;
            hands = cookHands;
            rest = restMaterial;
            warn = warnMaterial;
        }

        public Vector3 At(double time) { T.Board(index, time, out Vector3 at, out _); return at; }

        protected override void Local(double time, out Vector3 offset, out Quaternion turn)
        {
            T.Board(index, time, out Vector3 at, out float tilt);
            offset = at - new Vector3(T.BoardX, B.TableY, T.BoardZ[index]);
            turn = Quaternion.AngleAxis(-tilt, Vector3.forward);
        }

        protected override void FixedUpdate()
        {
            base.FixedUpdate();
            if (!ObstacleClock.Authority) return;
            double now = ObstacleClock.Now + phase;
            if (T.Board(index, now, out Vector3 at, out _) != 5) return;
            long round = T.BoardRound(index, now);
            if (round != tippedRound) { tipped.Clear(); tippedRound = round; }
            var frame = transform.parent;
            Vector3 centre = frame.TransformPoint(at + new Vector3(0f, 1.2f, 0f)), half = new Vector3(T.BoardW * .5f + .2f, 1.2f, T.BoardDepth * .5f + .2f);
            int n = Physics.OverlapBoxNonAlloc(centre, half, near, frame.rotation, ~0, QueryTriggerInteraction.Ignore);
            Vector3 hit = frame.TransformDirection(new Vector3(push, lift, 0f));
            for (int i = 0; i < n; i++)
            {
                var actor = ImportedObstacleActor.Find(near[i]);
                if (actor == null || !actor.CanReceiveObstacle || !tipped.Add(actor)) continue;
                actor.AddObstacleHit(hit, knockdown);
                Tipped++;
            }
        }

        void LateUpdate() => PosePicture(ObstacleClock.Now + phase);

        // The chopper's hands on the board's end go red for the last 0.6 s at the table (it is about to be lifted).
        public void PosePicture(double time)
        {
            float u = (float)T.Mod(time - T.BoardAt[index], T.BoardCycle);
            bool lifting = u >= T.BoardSpans[0] - .6f && u < T.BoardSpans[0] + T.BoardSpans[1];
            var m = lifting ? warn : rest;
            foreach (var r in hands)
                if (r != null && m != null) r.sharedMaterial = m;
        }
    }

    // ④ A pan on the range: lifts and shakes (red rim, the warning), then flicks up and tilts - whoever is in it is tossed
    //    up 3.5 m and outwards by how far from the middle he stood (once a toss; knocked down). This object is the middle of
    //    the pan's bottom.
    public sealed class FlipPan : RampartMover, IKitchenPicture
    {
        [SerializeField] int index;
        [SerializeField] Renderer[] rim = new Renderer[0];
        [SerializeField] Material rest, warn;
        [SerializeField] float outwards = 1.6f, knockdown = 1.2f;

        readonly Collider[] near = new Collider[48];
        readonly HashSet<ImportedObstacleActor> tossed = new HashSet<ImportedObstacleActor>();
        long tossedRound = long.MinValue;

        public int Index => index;
        public int Tossed { get; private set; }

        public void Configure(int i, Renderer[] rimPictures, Material restMaterial, Material warnMaterial)
        {
            index = i;
            rim = rimPictures;
            rest = restMaterial;
            warn = warnMaterial;
        }

        protected override void Local(double time, out Vector3 offset, out Quaternion turn)
        {
            int s = T.Pan(index, time, out float k);
            if (s == 1)
            {
                offset = new Vector3(0f, .12f * T.Ease(k / .3f), 0f);
                turn = Quaternion.AngleAxis(2.5f * Mathf.Sin((float)time * 40f), Vector3.forward);
            }
            else if (s == 2)
            {
                float a = Mathf.Sin(Mathf.PI * k);
                offset = new Vector3(0f, .12f + .5f * a, 0f);
                turn = Quaternion.AngleAxis(22f * a, Vector3.forward);
            }
            else
            {
                offset = Vector3.zero;
                turn = Quaternion.identity;
            }
        }

        protected override void FixedUpdate()
        {
            base.FixedUpdate();
            if (!ObstacleClock.Authority) return;
            double now = ObstacleClock.Now + phase;
            if (T.Pan(index, now, out float k) != 2 || k > .35f) return;
            long round = T.PanToss(index, now);
            if (round != tossedRound) { tossed.Clear(); tossedRound = round; }
            Vector3 centre = StartPosition + StartRotation * new Vector3(0f, 1.1f, 0f), half = new Vector3(T.PanD * .5f + .2f, 1.1f, T.PanD * .5f + .2f);
            int n = Physics.OverlapBoxNonAlloc(centre, half, near, StartRotation, ~0, QueryTriggerInteraction.Ignore);
            float up = Mathf.Sqrt(2f * -Physics.gravity.y * T.TossH);
            for (int i = 0; i < n; i++)
            {
                var actor = ImportedObstacleActor.Find(near[i]);
                if (actor == null || !actor.CanReceiveObstacle) continue;
                Vector3 off = actor.Position - StartPosition;
                off.y = 0f;
                if (off.magnitude > T.PanD * .5f + .2f || !tossed.Add(actor)) continue;
                actor.AddObstacleHit(off * outwards + Vector3.up * up, knockdown);
                Tossed++;
            }
        }

        void LateUpdate() => PosePicture(ObstacleClock.Now + phase);

        public void PosePicture(double time)
        {
            var m = T.Pan(index, time, out _) != 0 ? warn : rest;
            foreach (var r in rim)
                if (r != null && m != null) r.sharedMaterial = m;
        }
    }
}
