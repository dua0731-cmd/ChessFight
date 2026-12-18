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
        //    back onto the tier) while the other place opens.
        //    R1079, the chain: only the top row's handful is pulled by the washer; it falls off the tier's edge (ChainFall),
        //    rolls north across the tier below (ChainRoll, knocking down whoever it meets) and leans on that row's rack until it
        //    knocks that handful out (ChainStep after its own place opened) - so the rows below open in the same place one after
        //    another, ChainStep apart, and the last handful rolls off onto the scullery floor into the first drum's mouth.
        //    Whoever drops in right behind the rolling plates walks up to each next gap as it opens.
        public const float ChainStep = 1.5f, ChainFall = .55f, ChainRoll = .35f;
        public static readonly float[] RackZ = { 12f, 16f, 20f };
        public static readonly float[] GapX = { -32.5f, -29.5f };
        public static readonly float[] RackAt = { 0f, ChainStep, 2f * ChainStep };
        public const float Plate = 1.35f, Slot = .3f, GapW = 1.5f, RackCycle = 6f, RackOpen = 2.4f, RackWarn = .6f, RackDrop = .25f;
        // R1076: the racks stand two rows of plates high (a shelf between them), 2.8 m - over a pawn's jump and dive (one row,
        // 1.35 m, was jumped and dived over, down the dresser without the gaps). A handful is both rows' five plates.
        public const int RackRows = 2, HandfulPlates = 5 * RackRows;
        public const float RackShelf = .1f, RackH = Plate * RackRows + RackShelf;

        // R1079: where an open place's dry handful is, from its place's foot (`row`'s rack, the pivot of its picture), `u` s after
        // the place opened; false once it is gone (into the next rack, or the drum). `rolling`: falling or rolling (it hits).
        public static bool HandfulTrip(int row, float u, out Vector3 offset, out bool rolling)
        {
            offset = Vector3.zero;
            rolling = false;
            bool last = row == RackZ.Length - 1;
            float zm = RackZ[row] - Plate * .5f, top = B.TierY[row], below = B.TierY[row + 1], radius = Plate * .5f;
            float edge = RackZ[row] + radius + .05f, end = last ? RackZ[row] + 4f : RackZ[row + 1] - Plate - radius - .05f;
            if (u < 0f || u >= (last ? ChainFall + ChainRoll * 2f : ChainStep)) return false;
            float y, z;
            if (u < ChainFall) { float f = u / ChainFall; y = top + (below - top) * f * f; z = zm + (edge - zm) * f; }
            else
            {
                float f = Mathf.Clamp01((u - ChainFall) / (last ? ChainRoll * 2f : ChainRoll));
                y = below;
                z = edge + (end - edge) * f;
            }
            rolling = u > .3f && u < ChainFall + (last ? ChainRoll * 2f : ChainRoll);
            offset = new Vector3(0f, y - top, z - zm);
            return true;
        }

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

        //    The cradle (R1097 12-17, the user: "눕힌 솥 굴 바닥에 굴리는 거 밑에도 같이 돌아가면서 상호작용 할 수 있게 해"):
        //    two oak rollers under every drum (x DrumX -+ CradleX, axis CradleY up, CradleInset in from each mouth); the drum's
        //    iron hoops (HoopR, rk_k1_scullery.py) ride on their iron collars (RollerR), so each roller turns against its drum
        //    with no slip at the hoop - about 10 turns of the roller for one of the drum. Solid (RollerBody, the oak), and its
        //    face carries whoever leans on it from the wedge beside the drum, as the drum's inside does.
        public const float CradleX = 1.6f, CradleY = .25f, CradleInset = .15f, RollerR = .27f, RollerBody = .25f, HoopR = 2.8f;
        public const float RollerPerDrum = -HoopR / RollerR;
        public static float CradleLength => DrumL - 2f * CradleInset;
        // Roller n (0 .. 2 * Drums - 1): the west side's under drums 1 .. 5, then the east side's.
        public static Vector3 CradleRoller(int n) =>
            new Vector3(DrumX + (n < Drums ? -CradleX : CradleX), CradleY, DrumStart(n % Drums) + DrumL * .5f);
        // Its turn in degrees about +z (the picture) and its spin in rad/s about +z (its face's speed).
        public static float RollerTurn(double t) => RollerPerDrum * DrumTurn(t);
        public static float RollerSpin(double t) => RollerPerDrum * DrumSpin(t) * RollV / (DrumD * .5f);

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
        // R1073: a stroke that lands within ChopPin of a pawn's middle wedges it on the knife (carried to the pause's top,
        // then shaken off west); further out, within ChopEdge, it only grazes it (knocked down, as before).
        public const float ChopPin = .25f;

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

        // Seconds until pan i's next warning (pictures: its fire swells before it, RoyalKitchenFx.Burners).
        public static float PanUntilWarn(int i, double t) => PanCycle - (float)Mod(t - Array.IndexOf(TossOrder, i) * TossEvery, PanCycle);

        public static long PanToss(int i, double t) => (long)Math.Floor((t - Array.IndexOf(TossOrder, i) * TossEvery) / PanCycle);

        // ⑤ The loose roasts (RoyalKitchenRoasts): five spit racks cut into the mantel (6 m), two roasts each (5 m long, 2 m
        //    thick) on spits 0.7 m under the shelf, front (z 101) and back (z 103). One of each two is loose: once someone
        //    stands on its middle 4 m (all but 0.5 m at each end) it swings round its spit at once (0.05 s, then 0.4 s) and drops him
        //    into the smoke over the fire (5 s: "5초로 늘려", a wrong pick about 6.9 s). R1097 12-17 (user: "A안으로"): it was the middle 2 m for 0.25 s and 3 s - a sprint
        //    jump (2.5 - 3.1 m) from a roast's end cleared the middle 2 m, and a hop sideways onto the other roast within 0.25 s
        //    cost under 1 s, so a good leader never paid.
        public static readonly float[] RoastGapX0 = { 24f, 16f, 8f, 0f, -8f };   // each rack x0 .. x0 + RoastGap
        public static readonly float[] RoastLaneZ = { 101f, 103f };
        public const float RoastGap = 6f, Piece = 2f, RoastL = 5f, RoastD = 2f, SpitDrop = .7f;
        public const float RoastMid = 2f, RoastSettle = .05f, RoastFlip = .4f, RoastGone = 1f, RoastEnd = 1.5f;
        public static float SpitY => B.MantleY - SpitDrop;                       // 11.1
        public static float RoastTop => SpitY + RoastD * .5f;                    // 12.1
        public static float RoastX(int gap) => RoastGapX0[gap] + RoastGap * .5f;
        public const float SmokeTop = 8.8f, SmokeDelay = 5f, Respawn = 1.5f;
        // R1097 12-17 (the user: "바닥으로 떨어지는 것보다 왼쪽으로 돌려서 왼쪽 바닥으로 떨어지게 해"): a loose roast rolls its top
        // south - left, walking west along the mantel - and throws whoever is on it off that way, onto the cooks' floor in
        // front of the hearth (m/s, up and south, per lane: the back one's has to clear the front roast, 3 m of it). A box in
        // front of each rack (RoastCatchZ0 .. the mantel's front, up to 1.5 m under its top) catches the fall before the 8 m
        // rule and keeps SmokeDelay, so a wrong pick still costs about 6.9 s; he lies on the floor till then.
        public static readonly Vector2[] RoastThrow = { new Vector2(3f, 4.5f), new Vector2(4f, 7.5f) };
        public const float RoastThrowDown = 1.2f, RoastCatchZ0 = 92f;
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
        // R1079: who each rolling handful has knocked down this trip.
        long[] rolledHalf = new long[0];
        HashSet<ImportedObstacleActor>[] rolled = new HashSet<ImportedObstacleActor>[0];
        Vector3[] home = new Vector3[0];

        public int Count => handfuls.Length;
        public int Pushes { get; private set; }
        public int Rolls { get; private set; }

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
                if (ObstacleClock.Authority && s == 1) Roll(k, now);
                if (!ObstacleClock.Authority || s != 3) continue;
                long half = T.RackHalf(k / 2, now);
                if (half == pushedHalf[k]) continue;
                pushedHalf[k] = half;
                Push(k);
            }
        }

        // R1079: the falling or rolling dry handful knocks down whoever it meets (once a trip), on along its way (north).
        void Roll(int k, double now)
        {
            int row = k / 2;
            float u = (float)T.Mod(now - T.RackAt[row], T.RackCycle * .5);
            if (!T.HandfulTrip(row, u, out var offset, out bool rolling) || !rolling) return;
            if (rolledHalf.Length != handfuls.Length)
            {
                rolledHalf = new long[handfuls.Length];
                rolled = new HashSet<ImportedObstacleActor>[handfuls.Length];
                for (int i = 0; i < rolled.Length; i++) { rolled[i] = new HashSet<ImportedObstacleActor>(); rolledHalf[i] = long.MinValue; }
            }
            long half = T.RackHalf(row, now);
            if (half != rolledHalf[k]) { rolledHalf[k] = half; rolled[k].Clear(); }
            Vector3 foot = new Vector3(T.GapX[k % 2], B.TierY[row], T.RackZ[row] - T.Plate * .5f) + offset;
            if (foot.z < T.RackZ[row] + .3f) return;   // still in its own place
            Vector3 centre = foot + new Vector3(0f, T.Plate * .5f, 0f), size = new Vector3(T.GapW * .5f, T.Plate * .5f, T.Plate * .5f);
            int n = Physics.OverlapBoxNonAlloc(transform.TransformPoint(centre), size, near, transform.rotation, ~0, QueryTriggerInteraction.Ignore);
            Vector3 hit = transform.TransformDirection(new Vector3(0f, 2f, 2.5f));
            for (int i = 0; i < n; i++)
            {
                var actor = ImportedObstacleActor.Find(near[i]);
                if (actor == null || !actor.CanReceiveObstacle || !rolled[k].Add(actor)) continue;
                actor.AddObstacleHit(hit, .9f);
                Rolls++;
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
                // R1077: rows 2 and 3 have the cubby front over them - their wet plates are held out in front of the gap instead.
                Vector3 held = k < 2 ? new Vector3(0f, 1.6f + T.Plate, 0f) : new Vector3(0f, .3f, -T.Plate - .4f);
                bool seen = true;
                if (s == 1)   // R1079: off the tier, rolling to the next rack (or the drum), then gone
                {
                    float u = (float)T.Mod(time - T.RackAt[k / 2], T.RackCycle * .5);
                    seen = T.HandfulTrip(k / 2, u, out var trip, out _);
                    at += trip;
                }
                // R1097 (12-18 Steam test): the wobble in double - online the clock is Steam's Unix seconds, and a float
                // of it only steps every 128 s (the wet plates stood still online, PITFALLS 11).
                else if (s == 2) at += held + new Vector3(0f, .05f * (float)Math.Sin(time * 30.0 + k), 0f);
                else if (s == 3)
                {
                    float u = (float)T.Mod(time - T.RackAt[k / 2], T.RackCycle * .5);
                    at += held * (1f - T.Ease(u / T.RackDrop));
                }
                pictures[k].localPosition = at;
                var m = s == 2 || s == 3 ? wet : dry;
                for (int p = k * T.HandfulPlates; p < (k + 1) * T.HandfulPlates && p < plates.Length; p++)
                {
                    if (plates[p] == null) continue;
                    if (m != null) plates[p].sharedMaterial = m;
                    plates[p].enabled = seen;
                }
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

    // ② One roller of the drums' cradle (R1097 12-17): this object sits on the roller's axis, kitchen-aligned (+z along it).
    //    Its collider stands still (a round body turning in place); its face's speed is the roller's spin, read by whoever
    //    leans on it (IMovingSurface, as KitchenDrum). `turning` - the pictures, and the model pieces the dressing cuts
    //    out of the cradle model for it (RoyalKitchenDressing.Rollers.cs) - turns on the clock (RollerTurn).
    public sealed class CradleRoller : MonoBehaviour, IMovingSurface, IRampartPreview, IKitchenPicture
    {
        [SerializeField] int index;
        [SerializeField] Transform turning;

        public int Index => index;
        public Transform Turning => turning;

        public void Configure(int rollerIndex, Transform turningPictures)
        {
            index = rollerIndex;
            turning = turningPictures;
        }

        // Only on its face (from 0.15 m inside it to 0.1 m off it, between its ends).
        public Vector3 PointVelocity(Vector3 worldPoint)
        {
            var p = transform.InverseTransformPoint(worldPoint);
            if (Mathf.Abs(p.z) > T.CradleLength * .5f + .05f) return Vector3.zero;
            float r = new Vector2(p.x, p.y).magnitude;
            if (r < T.RollerBody - .15f || r > T.RollerR + .1f) return Vector3.zero;
            float w = T.RollerSpin(ObstacleClock.Now);
            return transform.TransformDirection(new Vector3(-p.y * w, p.x * w, 0f));
        }

        public Quaternion DeltaRotation => Quaternion.identity;

        void LateUpdate() => PosePicture(ObstacleClock.Now);

        public void Preview(double time) => PosePicture(time);

        public void PosePicture(double time)
        {
            if (turning != null) turning.localRotation = Quaternion.AngleAxis(T.RollerTurn(time), Vector3.forward);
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
    // R1073 (user 12-10): "송송 써는 칼을 폰이 스치면 지금 상태 유지 만약 칼이랑 플레이어가 칼 날에 걸리면 칼에 끼고 칼이 송송
    // 거리면 같이 올라가는 끼는 현상을 해". A stroke that grazes a pawn (within ChopEdge of the blade, but not on its middle)
    // knocks it down west as before. One that lands on its middle (within T.ChopPin) wedges it on the knife: its hips are
    // jointed to the knife, it goes limp and goes up and down with the strokes that are left, up to the top of the pause
    // (2.6 m), and is shaken off west there and knocked down. The knife and the wedged pawn do not collide meanwhile (they
    // overlap), and again 0.6 s after. Only on the PC that simulates the characters (ObstacleClock.Authority), as every hit.
    // A pawn on the knife is not "stuck" for the R key (IDeviceHold).
    public sealed class ChopperKnife : RampartMover, IKitchenPicture, IDeviceHold
    {
        [SerializeField] int index;
        [SerializeField] Renderer[] arm = new Renderer[0];
        [SerializeField] Material rest, warn;
        [SerializeField] float push = 3f, lift = 1.5f, knockdown = 1.2f;

        sealed class Pin
        {
            public ICharacterDriver driver;
            public IHitReceiver hits;
            public Rigidbody body;
            public FixedJoint joint;
            public Vector3 local;
            public Collider[] parts;
        }

        readonly Collider[] near = new Collider[32];
        readonly HashSet<ImportedObstacleActor> struck = new HashSet<ImportedObstacleActor>();
        readonly List<Pin> pins = new List<Pin>();
        readonly List<(Collider[] parts, float until)> apart = new List<(Collider[], float)>();
        Collider[] own = new Collider[0];
        Rigidbody knifeBody;
        long struckStroke = long.MinValue;

        public int Index => index;
        public int Hits { get; private set; }
        public int Wedged { get; private set; }     // pawns caught on the blade, all told
        public int ShakenOff { get; private set; }  // of them, shaken off at the pause's top
        public bool Holding => pins.Count > 0;

        public void Configure(int i, Renderer[] armPictures, Material restMaterial, Material warnMaterial)
        {
            index = i;
            arm = armPictures;
            rest = restMaterial;
            warn = warnMaterial;
        }

        public Vector2 Blade(double time) { T.Knife(index, time, out float x, out float h); return new Vector2(x, h); }

        protected override void Awake()
        {
            base.Awake();
            knifeBody = GetComponent<Rigidbody>();
            own = GetComponentsInChildren<Collider>(true);
        }

        void OnEnable() => DeviceHold.Add(this);

        void OnDisable()
        {
            DeviceHold.Remove(this);
            for (int i = pins.Count - 1; i >= 0; i--) Drop(pins[i], false);
            foreach (var (parts, _) in apart) Pass(parts, false);
            apart.Clear();
        }

        protected override void Local(double time, out Vector3 offset, out Quaternion turn)
        {
            T.Knife(index, time, out float x, out float h);
            offset = new Vector3(x - T.ChopX0[index], h, 0f);
            turn = Quaternion.identity;
        }

        protected override void FixedUpdate()
        {
            base.FixedUpdate();
            for (int i = apart.Count - 1; i >= 0; i--)
                if (Time.time >= apart[i].until) { Pass(apart[i].parts, false); apart.RemoveAt(i); }
            if (!ObstacleClock.Authority) return;
            double now = ObstacleClock.Now + phase;
            int state = T.Knife(index, now, out float x, out float h);
            Carry(state, h);
            if (state != 1 || h > .35f) return;
            long k = T.KnifeStroke(index, now);
            if (k != struckStroke) { struck.Clear(); struckStroke = k; }
            Vector3 local = new Vector3(x - T.ChopX0[index], .9f, 0f);
            Vector3 centre = StartPosition + StartRotation * local, half = new Vector3(T.ChopEdge, .9f, T.ChopBlade * .5f + .1f);
            int n = Physics.OverlapBoxNonAlloc(centre, half, near, StartRotation, ~0, QueryTriggerInteraction.Ignore);
            Vector3 hit = StartRotation * new Vector3(-push, lift, 0f);
            for (int i = 0; i < n; i++)
            {
                var actor = ImportedObstacleActor.Find(near[i]);
                if (actor == null || !actor.CanReceiveObstacle) continue;
                var driver = near[i].GetComponentInParent<ICharacterDriver>();
                if (driver != null && PinOf(driver) != null) continue;
                if (!struck.Add(actor)) continue;
                if (driver != null && OnTheEdge(driver, x) && Wedge(driver, now)) continue;
                actor.AddObstacleHit(hit, knockdown);
                Hits++;
            }
        }

        // The pawn's middle (its hips) under the edge: within ChopPin across the blade and along its length.
        bool OnTheEdge(ICharacterDriver driver, float x)
        {
            var hips = driver.FollowTarget;
            if (hips == null) return false;
            var l = Quaternion.Inverse(StartRotation) * (hips.position - StartPosition);
            return Mathf.Abs(l.x - (x - T.ChopX0[index])) <= T.ChopPin && Mathf.Abs(l.z) <= T.ChopBlade * .5f;
        }

        bool Wedge(ICharacterDriver driver, double now)
        {
            var owner = driver as Component;
            var body = driver.FollowTarget != null ? driver.FollowTarget.GetComponent<Rigidbody>() : null;
            var hits = owner != null ? owner.GetComponentInParent<IHitReceiver>() : null;
            if (owner == null || body == null || body.isKinematic || hits == null || knifeBody == null) return false;
            var pin = new Pin { driver = driver, hits = hits, body = body, parts = owner.GetComponentsInChildren<Collider>() };
            Pass(pin.parts, true);
            pin.joint = body.gameObject.AddComponent<FixedJoint>();
            pin.joint.connectedBody = knifeBody;
            pin.joint.enableCollision = false;
            pin.local = transform.InverseTransformPoint(body.position);
            pins.Add(pin);
            // Limp for the ride (the strokes left and the climb to the pause's top), then the knockdown after.
            float u = (float)T.Mod(now - T.ChopAt[index], T.ChopCycle);
            float ride = Mathf.Max(0f, T.ChopBusy + .3f * T.ChopPause - u);
            hits.ApplyHit(Vector3.zero, ride + knockdown, 0f, true);
            Wedged++;
            return true;
        }

        // The wedged ride: let go at the pause's top (shaken off west), or at once if the pawn went elsewhere (a respawn).
        void Carry(int state, float h)
        {
            for (int i = pins.Count - 1; i >= 0; i--)
            {
                var pin = pins[i];
                var hipsOwner = pin.driver as Component;
                if (pin.body == null || pin.joint == null || hipsOwner == null || !hipsOwner.gameObject.activeInHierarchy
                    || (pin.body.position - transform.TransformPoint(pin.local)).sqrMagnitude > 4f) { Drop(pin, false); continue; }
                if (state == 0 && h >= T.ChopHighH - .05f) { Drop(pin, true); ShakenOff++; }
            }
        }

        void Drop(Pin pin, bool shake)
        {
            pins.Remove(pin);
            if (pin.joint != null) Destroy(pin.joint);
            if (pin.parts != null) apart.Add((pin.parts, Time.time + .6f));
            if (shake && pin.hits != null) pin.hits.ApplyHit(StartRotation * new Vector3(-push, 0f, 0f), knockdown, 0f, true);
        }

        Pin PinOf(ICharacterDriver driver)
        {
            foreach (var pin in pins)
                if (pin.driver == driver) return pin;
            return null;
        }

        void Pass(Collider[] parts, bool through)
        {
            if (parts == null) return;
            foreach (var a in parts)
                if (a != null)
                    foreach (var b in own)
                        if (b != null) Physics.IgnoreCollision(a, b, through);
        }

        // IDeviceHold: hips by the blade as the shared clock has it now (every PC alike), or one this PC has wedged.
        public bool Holds(Vector3 hips)
        {
            foreach (var pin in pins)
                if (pin.body != null && (pin.body.position - hips).sqrMagnitude < 1f) return true;
            if (!isActiveAndEnabled) return false;
            T.Knife(index, ObstacleClock.Now + phase, out float x, out float h);
            var l = Quaternion.Inverse(StartRotation) * (hips - StartPosition);
            return Mathf.Abs(l.x - (x - T.ChopX0[index])) <= .8f && Mathf.Abs(l.z) <= T.ChopBlade * .5f + .5f
                   && l.y > -.5f && l.y < h + T.BladeH + 1.5f;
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
                // R1097 (12-18 Steam test): in double - a float of the online clock (Unix seconds) steps every 128 s:
                // the shake froze online.
                turn = Quaternion.AngleAxis(2.5f * (float)Math.Sin(time * 40.0), Vector3.forward);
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
