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

        // R1097 12-19, the racks' new staging (the user: "접시 꽂이는 연출 애니메이션 부터 다시 만들어야 해 지금 너무
        // 부자연스러워"; picked: the plates that fall pour on through every gap below, the wet ones come in a basket on a
        // pulley's rope). Pictures only - the colliders, the hits and the pushes keep the times above.
        //  - Plate p of a handful (0 - 4 the lower row west to east, 5 - 9 the upper) where it stands in the gap, from the
        //    place's foot (gap x, tier top, rack middle).
        public static Vector3 HandfulRest(int p) =>
            new Vector3(-2f * Slot + p % 5 * Slot, Plate * .5f + p / 5 * (Plate + RackShelf), 0f);
        //  - The plate hoists (rk_k1_hoist.py; picked "도르래 바구니" after the washer's long arm: "아니 뭔 고무고무냐? ㅋㅋ"):
        //    over every gap place a pulley on a beam lets down a wire plate basket on a rope (it leaves the sheave at PulleyY,
        //    over the hover line). The basket's frame: its origin on the plates' foot middle (the handful stands in it as in
        //    the gap, HandfulRest), open to the south; its ring BasketRing over the origin; row 1's hook hinged on its front
        //    top edge (BasketTop, BasketFront). Raised, it hangs with its bottom at ParkY.
        // 12-20 ("접시 연결부 상호작용 하게 모델링 해"): the sheave (rk_k1_sheave) turns about its axle at PulleyY, SheaveR off the rope (gap 1 west, gap 2 east)
        public const float SheaveR = .24f;
        public const float PulleyY = 20.3f, ParkY = 16.2f, BasketRing = 3.55f, BasketTop = 2.92f, BasketFront = -.74f;
        //  - Hover: over the drop just north of the gap, its bottom HoverY over the tier's top (over a pawn's head: whoever
        //    comes out of the gap passes under it; over the cubby front of the rack below too), HoverZ north of the rack's
        //    middle. Dock: tipped DockTilt to the south, its open side against the rack's north face. Hooked (row 1): low and
        //    further out, its hook's bar on the top plates' north rims, under the rack's top board.
        public const float HoverZ = Plate * .5f + 1.9f, HoverY = 3f, DockZ = Plate * .5f + .76f, DockY = .12f, DockTilt = 6f,
                           HookZ = Plate * .5f + 1.05f;
        //  - When, s into the place's half (see PlateRacks).
        public const float LowerAt = 1.1f, DockAt = 2.75f, SlideAt = 2.95f, SlideEnd = 3.15f, BackAt = 3.45f, ParkedAt = 4.6f,
                           HookDownAt = 5f, HookedAt = 5.6f, YankEnd = .25f, HookUpEnd = .95f;
        //  - The plates that fall off the last tier break on the scullery's flagstones (the user, 12-19: "최종 밑은 깨지게
        //    해줘" - they rolled on into the first drum; then, of five flat wedges: "왤케 대충 하는 거야 종이가 찢어져
        //    보이잖아 유리가 깨져 보이게 해야지 이 기술 알아와서 연출해"). The games' way: pre-fractured pieces
        //    (rk_k1_shard_<set>_<piece>, rk_k1_hoist.py: Voronoi cells of the plate, closed where they broke with the
        //    unglazed body, small round the point it hit - its rim's lowest point - and big away from it), ShardSets breaks
        //    taken in turn plate by plate; each piece lies flat about its own middle (ShardMiddle, the flat plate's frame, x
        //    and z; ShardReach its size). They burst away from the point it hit, the small ones faster and spinning harder,
        //    bounce twice on the stones, slide and stop, and shrink away (ShardFade - ShardGone s after the break), with
        //    chips and dust thrown out (RoyalKitchenFx, PlateRacks.Broke).
        public const int Shards = 8, ShardSets = 3;
        public const float ShardFade = 1.6f, ShardGone = 1.95f;
        public static readonly Vector2[][] ShardMiddle =
            { new[] { new Vector2(0.569f, 0.17f), new Vector2(0.414f, 0.025f), new Vector2(0.486f, -0.231f), new Vector2(0.204f, 0.473f), new Vector2(0.236f, 0.172f), new Vector2(0.104f, -0.148f), new Vector2(-0.275f, 0.171f), new Vector2(-0.153f, -0.428f) }, new[] { new Vector2(0.514f, 0.161f), new Vector2(0.542f, -0.031f), new Vector2(0.503f, -0.301f), new Vector2(0.242f, 0.432f), new Vector2(0.109f, 0.082f), new Vector2(0.238f, -0.318f), new Vector2(-0.302f, 0.303f), new Vector2(-0.19f, -0.223f) }, new[] { new Vector2(0.569f, 0.132f), new Vector2(0.417f, 0.035f), new Vector2(0.505f, -0.202f), new Vector2(0.298f, 0.397f), new Vector2(0.085f, 0.077f), new Vector2(0.177f, -0.378f), new Vector2(-0.183f, 0.452f), new Vector2(-0.33f, -0.125f) } };
        public static readonly float[][] ShardReach =
            { new[] { 0.215f, 0.178f, 0.338f, 0.371f, 0.26f, 0.494f, 0.54f, 0.533f }, new[] { 0.22f, 0.171f, 0.273f, 0.344f, 0.331f, 0.383f, 0.493f, 0.556f }, new[] { 0.216f, 0.215f, 0.267f, 0.273f, 0.339f, 0.425f, 0.43f, 0.578f } };
        // the break a fallen plate (k * HandfulPlates + p) takes
        public static int ShardSet(int fallenPlate) => fallenPlate % ShardSets;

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
        public const float BrushIn = 1.2f, BrushOut = 1.2f, BrushReach = 1.1f, BrushH = .5f, BrushW = 2.4f, BrushSide = .5f, BrushAway = 6f;
        public const float BrushSlot = BrushIn + BrushOut, BrushCycle = 4f * BrushSlot;
        public const float BrushOver = 4.6f, BrushRise = 1.2f;   // drawn out, the head goes up over the screen (4.4 m) in its first 1.2 m aside
        //    R1097 12-20 (the user: "청소도구 움직임 경로를 원통과 원통 사이에 들어가서 위에 부분을 약고정 시킨 뒤 좌우로
        //    움직이게 연출 해" - the whole brush, stick and all, slid 4 m south and back, its top with it): in the gap the
        //    stick's top is held loosely beyond the screen (BrushGrip, from the head's place: where the stick's top end is
        //    as it comes in) and the brush is scrubbed to and fro across the gap - south, north, south (BrushSwings half
        //    swings in the 2.4 s, BrushReach into each drum's mouth; the south ones knock down). The stick passes out through
        //    the gap: the user, asked (a head deeper than about 1.2 m puts the held stick through the drum's shell), chose
        //    "틈 근처만 쓸기" over a bent brush that keeps the 4 m. The head turns with the stick (DrumBrush), the stick's
        //    top wanders a little round the grip.
        public const float BrushSwings = 3f;
        public static readonly Vector3 BrushGrip = new Vector3(5.4f, 5.39f, 0f);

        // Brush k (the one for gap k): 0 parked east, 1 coming in through the gap, 2 on a south swing (towards the
        // pawns), 3 on a north swing, 4 going out east. `depth` m south of the gap (north: below 0), `aside` m east of
        // the lane's middle.
        public static int Brush(int k, double t, out float depth, out float aside)
        {
            float u = (float)Mod(t - Array.IndexOf(BrushOrder, k) * BrushSlot, BrushCycle);
            depth = 0f;
            aside = BrushAway;
            if (u < BrushSlot)
            {
                depth = BrushReach * Mathf.Sin(Mathf.PI * BrushSwings * u / BrushSlot);
                aside = 0f;
                return depth >= 0f ? 2 : 3;
            }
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
        //    into the smoke over the fire (2 s since 12-20 - the user: "3초로 줄여", after "데드존 시간이 긴거 같은데", then "2초로 바꿔"; it was 5 s, "5초로 늘려" - a wrong pick about 3.8 s). R1097 12-17 (user: "A안으로"): it was the middle 2 m for 0.25 s and 3 s - a sprint
        //    jump (2.5 - 3.1 m) from a roast's end cleared the middle 2 m, and a hop sideways onto the other roast within 0.25 s
        //    cost under 1 s, so a good leader never paid.
        public static readonly float[] RoastGapX0 = { 24f, 16f, 8f, 0f, -8f };   // each rack x0 .. x0 + RoastGap
        public static readonly float[] RoastLaneZ = { 101f, 103f };
        public const float RoastGap = 6f, Piece = 2f, RoastL = 5f, RoastD = 2f, SpitDrop = .7f;
        public const float RoastMid = 2f, RoastSettle = .05f, RoastFlip = .4f, RoastGone = 1f, RoastEnd = 1.5f;
        public static float SpitY => B.MantleY - SpitDrop;                       // 11.1
        public static float RoastTop => SpitY + RoastD * .5f;                    // 12.1
        public static float RoastX(int gap) => RoastGapX0[gap] + RoastGap * .5f;
        public const float SmokeTop = 8.8f, SmokeDelay = 2f, Respawn = 1.5f;
        // R1097 12-17 (the user: "바닥으로 떨어지는 것보다 왼쪽으로 돌려서 왼쪽 바닥으로 떨어지게 해"): a loose roast rolls its top
        // south - left, walking west along the mantel - and throws whoever is on it off that way, onto the cooks' floor in
        // front of the hearth (m/s, up and south, per lane: the back one's has to clear the front roast, 3 m of it). A box in
        // front of each rack (RoastCatchZ0 .. the mantel's front, up to 1.5 m under its top) catches the fall before the 8 m
        // rule and keeps SmokeDelay, so a wrong pick still costs about 3.8 s (12-20, 2 s); he lies on the floor till then.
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
        [SerializeField] Renderer[] plates = new Renderer[0];       // every plate of the handfuls, 10 a handful (each in its own holder)
        [SerializeField] Material dry, wet;
        [SerializeField] Transform[] falls = new Transform[0];      // [row * 2 + gap]: the dry plates that left it, on down the dresser
        [SerializeField] Renderer[] fallen = new Renderer[0];       // their plates, 10 a place
        [SerializeField] Renderer[] shards = new Renderer[0];       // [fallen plate * Shards + piece]: the pieces it breaks into
        [SerializeField] Transform[] baskets = new Transform[0];    // [row * 2 + gap]: the wire basket that brings its wet plates
        [SerializeField] Transform[] ropes = new Transform[0];      // its rope (pulley to ring, PlateRacks stretches it)
        [SerializeField] Transform[] hooks = new Transform[0];      // row 1's baskets' hooks (null below)
        [SerializeField] Transform[] sheaves = new Transform[0];    // 12-20: its pulley's wheel, turned by the rope's run
        [SerializeField] float push = 4f, lift = 1f;

        readonly Collider[] near = new Collider[32];
        readonly HashSet<ImportedObstacleActor> pushed = new HashSet<ImportedObstacleActor>();
        long[] pushedHalf = new long[0];
        // R1079: who each rolling handful has knocked down this trip.
        long[] rolledHalf = new long[0];
        HashSet<ImportedObstacleActor>[] rolled = new HashSet<ImportedObstacleActor>[0];

        public int Count => handfuls.Length;
        public int Pushes { get; private set; }
        public int Rolls { get; private set; }
        // R1097 12-19 (sounds, RoyalKitchenSound): a pawn the rolling plates knocked down, a pawn the wet plates pushed back -
        // raised where it is judged (ObstacleClock.Authority), so the sound can be sent on to every PC.
        public event Action<ImportedObstacleActor> Rolled, Pushed;
        // A plate breaking on the scullery's flagstones (12-19), where it hit (world): RoyalKitchenFx throws chips and dust.
        // Raised as the pictures are posed (a picture only, on every PC).
        public event Action<Vector3> Broke;
        float[] brokeWas = new float[0];

        public void Configure(Collider[] handfulColliders, Transform[] handfulPictures, Renderer[] plateRenderers, Transform[] fallPictures,
                              Renderer[] fallRenderers, Renderer[] shardRenderers, Transform[] plateBaskets, Transform[] basketRopes,
                              Transform[] basketHooks, Material dryPlates, Material wetPlates, Transform[] pulleySheaves = null)
        {
            shards = shardRenderers;
            handfuls = handfulColliders;
            pictures = handfulPictures;
            plates = plateRenderers;
            falls = fallPictures;
            fallen = fallRenderers;
            baskets = plateBaskets;
            ropes = basketRopes;
            hooks = basketHooks;
            sheaves = pulleySheaves ?? new Transform[0];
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
                Rolled?.Invoke(actor);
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
                Pushed?.Invoke(actor);
            }
        }

        void LateUpdate() => PosePicture(ObstacleClock.Now);

        public void Preview(double time)
        {
            for (int k = 0; k < handfuls.Length; k++)
                if (handfuls[k] != null) handfuls[k].enabled = State(k, time) == 0;
            PosePicture(time);
        }

        // R1097 12-19, the staging (the user: "접시 꽂이는 연출 애니메이션 부터 다시 만들어야 해 지금 너무 부자연스러워" - the
        // dry handful slid off as one stiff block and vanished, the wet plates hung over the gap on nothing and buzzed).
        // Picked: the plates that fall pour on through every gap below; the wet ones come in a wire basket let down from a
        // pulley over the gap ("도르래 바구니" - a washer's big hand on a long arm came first: "아니 뭔 고무고무냐? ㅋㅋ").
        // Each place, `v` s after it last opened:
        //   0       its dry handful goes: row 1's is pulled out north by its basket's hook (let down empty from 5 s, the hook
        //           slid in over the top plates' north rims), rows 2 and 3's are knocked out by the plates leaning on them;
        //           plate by plate they tip off the tier's edge, land on the tier below with a bounce, roll north wobbling and
        //           fetch up against the next rack (0.9 s), leaning on one another - and go with that rack's handful when it
        //           is knocked out (1.5 s on), down to the scullery floor, where they break (12-19) and the pieces skid
        //           on north.
        //   1.1     the basket comes down from its pulley with the wet handful, slowing, a bounce on the rope,
        //   2.4     hangs over the drop just north of the gap, over a pawn's head, dripping (the warning: wet look),
        //   2.75    drops and swings in against the rack, tipped to the south, and the plates slide out of its open side into
        //           the gap (2.95 - 3.15) and rattle as they seat; it swings back out and is hauled up to its pulley (4.6).
        // Nothing here is judged: the colliders keep RoyalKitchenTimes.RackGap and HandfulTrip.
        Transform[] holders = new Transform[0], fallHolders = new Transform[0], shardHolders = new Transform[0];
        static readonly Vector3 RingLocal = new Vector3(0f, T.BasketRing, .03f);

        public void PosePicture(double time)
        {
            if (holders.Length != plates.Length || fallHolders.Length != fallen.Length || shardHolders.Length != shards.Length)
            {
                holders = new Transform[plates.Length];
                for (int i = 0; i < plates.Length; i++) holders[i] = plates[i] != null ? plates[i].transform.parent : null;
                fallHolders = new Transform[fallen.Length];
                for (int i = 0; i < fallen.Length; i++) fallHolders[i] = fallen[i] != null ? fallen[i].transform.parent : null;
                shardHolders = new Transform[shards.Length];
                for (int i = 0; i < shards.Length; i++) shardHolders[i] = shards[i] != null ? shards[i].transform.parent : null;
            }
            for (int k = 0; k < pictures.Length; k++)
            {
                if (pictures[k] == null) continue;
                int s = State(k, time);
                float v = (float)T.Mod(time - T.RackAt[k / 2] - k % 2 * T.RackCycle * .5, T.RackCycle);
                Vector3 foot = pictures[k].localPosition;   // the place's foot (gap x, tier top, rack middle): never moved
                Basket(k, v, foot, out var at, out var turn, out float fold);
                if (k < baskets.Length && baskets[k] != null)
                {
                    baskets[k].localPosition = at;
                    baskets[k].localRotation = turn;
                }
                if (k < hooks.Length && hooks[k] != null) hooks[k].localRotation = Quaternion.AngleAxis(95f * fold, Vector3.right);
                float run = k < ropes.Length && ropes[k] != null ? Rope(ropes[k], foot, at + turn * RingLocal) : 0f;
                // 12-20: the wheel turns as the rope runs off it (gap 1's rope on its east rim, gap 2's on its west)
                if (k < sheaves.Length && sheaves[k] != null)
                    sheaves[k].localRotation = Quaternion.Euler(0f, 0f, (k % 2 == 0 ? -1f : 1f) * run / T.SheaveR * Mathf.Rad2Deg);
                Held(k, s, v, foot, at, turn);
                if (k < falls.Length && falls[k] != null) Fallen(k, v, falls[k].localPosition);
            }
        }

        // Place k's basket: its origin (the plates' foot middle) and turn in the racks' frame, and how far its hook (row 1's)
        // is folded up (1) out of the way.
        static void Basket(int k, float v, Vector3 foot, out Vector3 at, out Quaternion turn, out float fold)
        {
            Vector3 park = new Vector3(0f, T.ParkY - foot.y, T.HoverZ), hover = new Vector3(0f, T.HoverY, T.HoverZ);
            Vector3 dock = new Vector3(0f, T.DockY, T.DockZ), hooked = new Vector3(0f, 0f, T.HookZ), clear = hooked + new Vector3(0f, 0f, .6f);
            Vector3 outward = hover + new Vector3(0f, 0f, .35f);
            Quaternion tipped = Quaternion.AngleAxis(-T.DockTilt, Vector3.right), back = Quaternion.AngleAxis(4f, Vector3.right);
            Vector3 pos = park;
            Quaternion rot = Quaternion.identity;
            float sway = .4f;
            fold = 1f;
            if (v >= T.LowerAt && v < T.RackOpen)          // let down full, slowing as it comes
            {
                float s = (v - T.LowerAt) / (T.RackOpen - T.LowerAt);
                pos = Vector3.LerpUnclamped(park, hover, 1f - (1f - s) * (1f - s) * (1f - s));
                sway = .4f + 1.6f * s;
            }
            else if (v >= T.RackOpen && v < T.DockAt)      // over the drop, dripping: it bobs on the rope and settles
            {
                float t = v - T.RackOpen;
                pos = hover + new Vector3(0f, -.14f * Mathf.Exp(-5f * t) * Mathf.Sin(15f * t), 0f);
                sway = 2f - 1.2f * t / (T.DockAt - T.RackOpen);
            }
            else if (v >= T.DockAt && v < T.SlideAt)       // dropped and swung in against the rack, tipping south
            {
                float s = T.Ease((v - T.DockAt) / (T.SlideAt - T.DockAt));
                pos = Vector3.Lerp(hover, dock, s);
                rot = Quaternion.Slerp(Quaternion.identity, tipped, s);
                sway = .8f * (1f - s);
            }
            else if (v >= T.SlideAt && v < T.SlideEnd)     // the plates slide out of it into the gap
            {
                pos = dock;
                rot = tipped;
                sway = 0f;
            }
            else if (v >= T.SlideEnd && v < T.BackAt)      // swinging back out, empty, a little past the hover line
            {
                float s = T.Ease((v - T.SlideEnd) / (T.BackAt - T.SlideEnd));
                pos = Vector3.Lerp(dock, outward, s);
                rot = Quaternion.Slerp(tipped, back, s);
                sway = 0f;
            }
            else if (v >= T.BackAt && v < T.ParkedAt)      // hauled up to its pulley
            {
                float s = T.Ease((v - T.BackAt) / (T.ParkedAt - T.BackAt));
                pos = Vector3.Lerp(outward, park, s);
                rot = Quaternion.Slerp(back, Quaternion.identity, s);
                sway = 1.2f * (1f - s) + .4f * s;
            }
            else if (k / 2 == 0 && v >= T.HookDownAt)      // row 1: let down empty, the hook swung down, slid in over the rims
            {
                float slide = T.HookedAt - .2f;
                if (v < slide)
                {
                    float s = (v - T.HookDownAt) / (slide - T.HookDownAt);
                    pos = Vector3.LerpUnclamped(park, clear, 1f - (1f - s) * (1f - s) * (1f - s));
                    fold = 1f - Smooth(.4f, 1f, s);
                    sway = .4f + 1f * s;
                }
                else
                {
                    pos = Vector3.Lerp(clear, hooked, T.Ease(Mathf.Clamp01((v - slide) / .2f)));
                    pos.z += .04f * Smooth(T.HookedAt, T.RackCycle, v);   // the rope takes the strain
                    fold = 0f;
                    sway = 0f;
                }
            }
            else if (k / 2 == 0 && v < T.HookUpEnd)        // row 1: the pull (north and up, swinging), then hauled up
            {
                Vector3 yanked = hooked + new Vector3(0f, .7f, 1.5f);
                if (v < T.YankEnd)
                {
                    float s = T.Ease(v / T.YankEnd);
                    pos = Vector3.Lerp(hooked + new Vector3(0f, 0f, .04f), yanked, s);
                    rot = Quaternion.Slerp(Quaternion.identity, Quaternion.AngleAxis(10f, Vector3.right), s);
                    fold = 0f;
                    sway = 0f;
                }
                else
                {
                    float s = T.Ease((v - T.YankEnd) / (T.HookUpEnd - T.YankEnd));
                    pos = Vector3.Lerp(yanked, park, s);
                    rot = Quaternion.Slerp(Quaternion.AngleAxis(10f, Vector3.right), Quaternion.identity, s);
                    fold = Smooth(.1f, .6f, s);
                    sway = 1.5f * (1f - s) + .4f * s;
                }
            }
            // a little pendulum swing about its ring (a hanging thing is never quite still)
            float h = k * 1.7f;
            var swing = Quaternion.Euler(sway * Mathf.Sin(2f * Mathf.PI * .55f * v + h), 0f, .7f * sway * Mathf.Sin(2f * Mathf.PI * .7f * v + 2f * h));
            turn = swing * rot;
            at = foot + pos + rot * RingLocal - turn * RingLocal;
        }

        // A rope from its pulley (over the place's hover line) to the basket's ring: the host turned along it, every child
        // (the grey line's holder, the hung model) stretched to its length (each is a metre down -y).
        static float Rope(Transform rope, Vector3 foot, Vector3 ring)
        {
            var pulley = new Vector3(foot.x, T.PulleyY, foot.z + T.HoverZ);
            Vector3 d = ring - pulley;
            rope.localPosition = pulley;
            rope.localRotation = Quaternion.FromToRotation(Vector3.down, d);
            var stretch = new Vector3(1f, Mathf.Max(.05f, d.magnitude), 1f);
            for (int i = 0; i < rope.childCount; i++) rope.GetChild(i).localScale = stretch;
            return d.magnitude;
        }

        // The plates in the gap or in the basket: gone from when the place opens till the basket comes down with the wet ones.
        void Held(int k, int s, float v, Vector3 foot, Vector3 at, Quaternion turn)
        {
            bool seen = v >= T.LowerAt;
            var m = s == 2 || s == 3 ? wet : dry;
            for (int p = 0; p < T.HandfulPlates; p++)
            {
                int i = k * T.HandfulPlates + p;
                if (i >= plates.Length || plates[i] == null) continue;
                Vector3 inBasket = at - foot + turn * T.HandfulRest(p), rest = T.HandfulRest(p);
                Vector3 where = rest;
                Quaternion how = Quaternion.identity;
                if (seen && v < T.SlideAt)            // in the basket: each a little loose in its wires
                {
                    where = inBasket;
                    how = turn * Quaternion.Euler(0f, 0f, .8f * Mathf.Sin(2f * Mathf.PI * 1.9f * v + 1.7f * p));
                }
                else if (seen && v < T.SlideEnd + .5f)
                {
                    // sliding out of its open side into the gap (the front ones first), then a rattle that dies away
                    float d = (4 - p % 5) * .008f + p / 5 * .02f, dur = T.SlideEnd - T.SlideAt - .05f;
                    float r = Mathf.Clamp01((v - T.SlideAt - d) / dur), e = 1f - (1f - r) * (1f - r);
                    Basket(k, T.SlideAt, foot, out var dockAt, out var dockTurn, out _);
                    where = Vector3.Lerp(dockAt - foot + dockTurn * rest, rest, e);
                    float a = Mathf.Max(0f, v - T.SlideEnd + .05f);
                    how = Quaternion.Slerp(dockTurn, Quaternion.identity, e)
                          * Quaternion.Euler(0f, 0f, 3f * Mathf.Exp(-10f * a) * Mathf.Sin(40f * a + 1.3f * p) * Mathf.Min(1f, r * 4f));
                }
                if (holders[i] != null)
                {
                    holders[i].localPosition = where;
                    holders[i].localRotation = how;
                }
                if (m != null) plates[i].sharedMaterial = m;
                plates[i].enabled = seen;
            }
        }

        // The dry plates that left place k (`u` s ago), on down the dresser.
        void Fallen(int k, float u, Vector3 foot)
        {
            for (int p = 0; p < T.HandfulPlates; p++)
            {
                int i = k * T.HandfulPlates + p;
                if (i >= fallen.Length || fallen[i] == null) continue;
                bool seen = Trip(k, p, u, out var at, out var turn, out float broke);
                if (brokeWas.Length != fallen.Length)
                {
                    brokeWas = new float[fallen.Length];
                    for (int q = 0; q < brokeWas.Length; q++) brokeWas[q] = float.NaN;
                }
                float was = brokeWas[i];
                brokeWas[i] = seen ? broke : -1f;
                if (seen && broke >= 0f && broke < .25f && !float.IsNaN(was) && (was < 0f || broke < was))
                    Broke?.Invoke(transform.TransformPoint(at + turn * Upright * new Vector3(T.Plate * .5f, 0f, 0f)));
                bool whole = seen && broke < 0f;
                if (whole && fallHolders[i] != null)
                {
                    fallHolders[i].localPosition = at - foot;
                    fallHolders[i].localRotation = turn;
                }
                if (dry != null) fallen[i].sharedMaterial = dry;
                fallen[i].enabled = whole;
                for (int j = 0; j < T.Shards; j++)
                {
                    int c = i * T.Shards + j;
                    if (c >= shards.Length || shards[c] == null) continue;
                    bool flying = seen && broke >= 0f;
                    if (flying && shardHolders[c] != null)
                    {
                        Shard(k, p, i, j, broke, at, turn, out var sat, out var sturn, out float size);
                        shardHolders[c].localPosition = sat - foot;
                        shardHolders[c].localRotation = sturn;
                        shardHolders[c].localScale = new Vector3(size, size, size);
                    }
                    shards[c].enabled = flying;
                }
            }
        }

        static readonly Quaternion Upright = Quaternion.AngleAxis(-90f, Vector3.forward);   // the flat plate's +y to the standing one's face (+x), its +x down

        // Piece j of fallen plate `i` (p of place k's handful) `b` s after it broke, the plate (`at`, `turn`) standing as it
        // hit the flagstones on its rim. Each piece starts where it was in the plate and bursts away from the point it hit
        // (and on north, the way the plate came): the small ones (near that point) fast, high and spinning hard, the big ones
        // slow and low. Two bounces, each losing most of its speed, the turn settling to lying flat (face up or over, a
        // little rocked), a slide to a stop, then it shrinks away. Kept between the scullery's walls and short of the drum.
        static void Shard(int k, int p, int i, int j, float b, Vector3 at, Quaternion turn, out Vector3 where, out Quaternion how, out float size)
        {
            int set = T.ShardSet(i);
            float h1 = Hash(k, p, 100 + j), h2 = Hash(k, p, 110 + j), h3 = Hash(k, p, 120 + j), h4 = Hash(k, p, 130 + j);
            Vector2 m = T.ShardMiddle[set][j];
            float big = Mathf.Clamp01((T.ShardReach[set][j] - .17f) / .4f);
            Quaternion from = turn * Upright;
            Vector3 start = at + from * new Vector3(m.x, 0f, m.y), hit = at + from * new Vector3(T.Plate * .5f, 0f, 0f);
            // out from the plate's middle in its own plane (north - south and up), and to either side of it: it stood
            // face east - west, so the pieces fan out sideways over the stones as well
            Vector3 away = start - at;
            away.y = 0f;
            away += new Vector3((h1 - .5f) * 2.4f, 0f, (h2 - .3f) * .8f);
            away = away.normalized;
            Vector3 vel = away * Mathf.Lerp(4.2f, 1.4f, big) * (.75f + .5f * h3) + new Vector3(0f, 0f, (1f + .8f * h2) * Mathf.Lerp(1f, .6f, big));
            float vy = Mathf.Lerp(2.8f, .9f, big) * (.7f + .6f * h3);
            const float g = 18f, lie = .04f, bounce = .3f, grip = .55f;
            // the flight down to the stones, then two bounces, then the slide (all from b = 0)
            float y0 = Mathf.Max(start.y, lie);
            float t0 = (vy + Mathf.Sqrt(vy * vy + 2f * g * (y0 - lie))) / g;
            float v1 = (g * t0 - vy) * bounce, t1 = 2f * v1 / g, v2 = v1 * bounce, t2 = 2f * v2 / g;
            Vector3 flat = new Vector3(vel.x, 0f, vel.z), pos;
            float y;
            if (b < t0) { pos = start + flat * b; y = y0 + vy * b - .5f * g * b * b; }
            else
            {
                pos = start + flat * t0;
                float a = b - t0;
                Vector3 f1 = flat * grip;
                if (a < t1) { pos += f1 * a; y = lie + v1 * a - .5f * g * a * a; }
                else
                {
                    pos += f1 * t1;
                    a -= t1;
                    Vector3 f2 = f1 * grip;
                    if (a < t2) { pos += f2 * a; y = lie + v2 * a - .5f * g * a * a; }
                    else
                    {
                        pos += f2 * t2;
                        a -= t2;
                        float slow = 5f + 2f * h2;
                        pos += f2 * grip * ((1f - Mathf.Exp(-slow * a)) / slow);
                        y = lie;
                    }
                }
            }
            pos.x = Mathf.Clamp(pos.x, -33.6f, -28.4f);
            pos.z = Mathf.Clamp(pos.z, T.RackZ[T.RackZ.Length - 1] + .15f, T.DrumZ0 - .4f);
            where = new Vector3(pos.x, Mathf.Max(lie, y), pos.z);
            // turning: free spin in the air, settling onto its face (or over) as it bounces
            Vector3 axis = new Vector3(h2 - .5f, .3f + h4, h1 - .5f).normalized;
            float spin = Mathf.Lerp(950f, 320f, big) * (.7f + .6f * h4);
            var free = Quaternion.AngleAxis(spin * b, axis) * from;
            float settled = t0 + t1 + t2;
            var rest = Quaternion.AngleAxis(360f * h4 + spin * .08f * Mathf.Min(b, settled + .6f), Vector3.up)
                       * (h3 < .35f ? Quaternion.AngleAxis(180f, Vector3.forward) : Quaternion.identity)
                       * Quaternion.AngleAxis((h2 - .5f) * 12f, Vector3.right);
            how = Quaternion.Slerp(free, rest, Smooth(t0 * .5f, settled + .05f, b));
            size = 1f - Smooth(T.ShardFade, T.ShardGone, b);
        }

        // Plate p of the handful that left place k, `u` s ago, in the racks' frame. It tips off its tier's edge (pulled, or
        // pushed by the plates leaning on it), lands on the tier below, rolls north and leans on the next rack, and goes
        // on with that rack's handful (`layer` handfuls behind it) - or, off the last tier, breaks on the flagstones: then
        // `broke` is how long ago (s; -1 while it is whole) and `at`, `turn` where it stood as it hit (12-19).
        static bool Trip(int k, int p, float u, out Vector3 at, out Quaternion turn, out float broke)
        {
            at = default;
            turn = Quaternion.identity;
            broke = -1f;
            int r = k / 2, last = T.RackZ.Length - 1;
            if (u < 0f) return false;
            int q = Mathf.Min(r + (int)(u / T.ChainStep), last), layer = q - r;
            float w = u - layer * T.ChainStep, end = q == last ? 1.2f + T.ShardGone : T.ChainStep;
            if (w >= end) return false;
            float radius = T.Plate * .5f, gx = T.GapX[k % 2];
            float h1 = Hash(k, p, 10 + layer), h2 = Hash(k, p, 20 + layer), h3 = Hash(k, p, 30 + layer), h4 = Hash(k, p, 60 + layer);
            int upper = p / 5;
            Vector3 start = layer == 0 ? new Vector3(gx, B.TierY[q], T.RackZ[q] - radius) + T.HandfulRest(p) : Lean(q - 1, layer - 1, k, p);
            float startTilt = layer == 0 ? 0f : LeanTilt(k, p, layer - 1), startYaw = layer == 0 ? 0f : LeanYaw(k, p, layer - 1);
            float delay = layer == 0 ? (upper == 1 ? 0f : .04f) + .03f * h1 : .06f + .05f * layer + .04f * h1;
            float landAt = T.ChainFall + (layer == 0 ? .05f * upper : .04f * layer) + .05f * (h2 - .5f);
            if (q == last && w >= landAt)
            {
                broke = w - landAt;
                if (broke >= T.ShardGone) return false;
                w = landAt - .0001f;   // pose it as it hit
            }
            float edge = T.RackZ[q], below = B.TierY[q + 1] + radius;
            var land = new Vector3(start.x + (h3 - .5f) * .2f, below, edge + radius + .12f + .3f * h4 - .1f * layer);
            Vector3 stop;
            float stopAt;
            if (q < last) { stop = Lean(q, layer, k, p); stopAt = T.ChainFall + T.ChainRoll + .08f * h1 + .03f * layer; }
            else { stop = land; stopAt = landAt + 1f; }   // (never reached: it breaks as it lands)
            float side = h2 - .5f, falling = 0f;
            if (w <= delay) at = start;
            else if (w < landAt)
            {
                float f = (w - delay) / (landAt - delay);
                float over = Mathf.Clamp01((edge + .05f - start.z) / Mathf.Max(.01f, land.z - start.z));   // its middle over the edge
                at = new Vector3(Mathf.Lerp(start.x, land.x, f), start.y, Mathf.Lerp(start.z, land.z, f));
                if (f > over)
                {
                    falling = (f - over) / Mathf.Max(.01f, 1f - over);
                    at.y = Mathf.Lerp(start.y, below, falling * falling);
                }
            }
            else
            {
                float rr = Mathf.Clamp01((w - landAt) / Mathf.Max(.01f, stopAt - landAt)), e = 1f - (1f - rr) * (1f - rr);
                at = Vector3.Lerp(land, stop, e);
                float bounce = (w - landAt) / .18f;
                if (bounce < 1f) at.y += .14f * (1f - .3f * layer) * Mathf.Sin(Mathf.PI * bounce);
                if (q < last && w > stopAt)
                {
                    float bump = (w - stopAt) / .22f;
                    if (bump < 1f) at.z -= .07f * Mathf.Sin(Mathf.PI * bump);   // fetches up on the rack and rocks back
                }
            }
            float spin = (at.z - start.z) / radius * Mathf.Rad2Deg, tilt, yaw;
            if (w < landAt)
            {
                float moving = Smooth(delay, delay + .2f, w);
                tilt = Mathf.Lerp(startTilt, 52f * side * falling, moving);
                yaw = Mathf.Lerp(startYaw, 36f * (h3 - .5f) * falling, moving);
            }
            else
            {
                float a = w - landAt, settle = q < last ? Smooth(stopAt - .1f, stopAt + .25f, w) : 0f;
                float wobble = 52f * side * Mathf.Exp(-3.2f * a) * Mathf.Cos(13f * a + 6f * h1);
                tilt = Mathf.Lerp(wobble, q < last ? LeanTilt(k, p, layer) : 0f, settle);
                yaw = Mathf.Lerp(36f * (h3 - .5f) * Mathf.Exp(-2f * a), q < last ? LeanYaw(k, p, layer) : 0f, settle);
            }
            turn = Quaternion.Euler(0f, yaw, tilt) * Quaternion.AngleAxis(spin, Vector3.right);
            return true;
        }

        // Where plate p (of place k's handful, `layer` handfuls back) stands leaning on rack q + 1: the upper row's plates
        // fetch up between the lower row's, a little behind; each handful behind the one before.
        static Vector3 Lean(int q, int layer, int k, int p)
        {
            float radius = T.Plate * .5f, h = Hash(k, p, 40 + layer), h2 = Hash(k, p, 50 + layer);
            int upper = p / 5;
            float x = T.GapX[k % 2] - 2f * T.Slot + p % 5 * T.Slot + (upper == 1 ? .075f : -.075f) + (layer % 2 == 1 ? .04f : -.04f) + (h - .5f) * .06f;
            float z = T.RackZ[q + 1] - T.Plate - radius - .04f - upper * .2f - layer * .42f - h2 * .05f;
            return new Vector3(x, B.TierY[q + 1] + radius, z);
        }

        static float LeanTilt(int k, int p, int layer)
        {
            float h = Hash(k, p, 70 + layer);
            return (h < .5f ? -1f : 1f) * (4f + 12f * Mathf.Abs(h - .5f));
        }

        static float LeanYaw(int k, int p, int layer) => (Hash(k, p, 80 + layer) - .5f) * 8f;

        static float Smooth(float a, float b, float x) => T.Ease((x - a) / (b - a));

        static float Hash(int a, int b, int c)
        {
            unchecked
            {
                uint x = (uint)(a * 73856093) ^ (uint)(b * 19349663) ^ (uint)(c * 83492791);
                x ^= x >> 13;
                x *= 0x5bd1e995;
                x ^= x >> 15;
                return (x & 0xFFFFFF) / 16777216f;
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
        // R1097 12-20 (its sounds): whoever the head hit on this PC (the judging one) - true knocked down on a south swing,
        // false pushed west as it came in through the gap.
        public event Action<ImportedObstacleActor, bool> Struck;

        public void Configure(int gapIndex, Collider headCollider)
        {
            gap = gapIndex;
            head = headCollider;
        }

        protected override void Local(double time, out Vector3 offset, out Quaternion turn)
        {
            int s = T.Brush(gap, time, out float depth, out float aside);
            offset = new Vector3(aside, T.BrushOver * T.Ease(aside / T.BrushRise), -depth);   // up over the screen as it goes aside
            // 12-20: swung about its loosely held top - the head turned so its stick points at the grip, which gives a
            // little (a hand, not a hinge), most at the ends of the swing
            float give = s == 2 || s == 3 ? Mathf.Abs(depth) / T.BrushReach : 0f;
            float gz = .12f * give * Mathf.Sin((float)time * 5.3f + gap * 1.7f);
            Vector3 toGrip = T.BrushGrip + new Vector3(0f, 0f, gz) - offset;
            float yaw = Mathf.Atan2(-toGrip.z, Mathf.Max(.5f, toGrip.x)) * Mathf.Rad2Deg;
            turn = Quaternion.AngleAxis(yaw, Vector3.up);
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
                Struck?.Invoke(actor, s == 2);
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
        readonly HashSet<ICharacterDriver> holding = new HashSet<ICharacterDriver>(), held = new HashSet<ICharacterDriver>();

        public int Riders { get; private set; }
        public int Thrown { get; private set; }
        // R1097 12-20 (its sounds): on this PC (the judging one) - someone took hold of the ring (B21), someone was thrown
        // off it at the top (B19).
        public event Action<Component> Gripped, Threw;
        public Transform Ring => ring;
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
            held.Clear();
            foreach (var driver in YardKit.CharactersNear(ring.position, T.RingW))
            {
                if (YardKit.GripOn(driver, body) == null) continue;
                Riders++;
                held.Add(driver);
                if (!holding.Contains(driver) && driver is Component taker) Gripped?.Invoke(taker);
                if (!top || stroke == thrownStroke) continue;
                var hits = (driver as Component)?.GetComponentInParent<IHitReceiver>();
                if (hits == null) continue;
                hits.ApplyHit(hit, 0f, 0f, true);
                Thrown++;
                if (driver is Component thrown) Threw?.Invoke(thrown);
            }
            holding.Clear();
            holding.UnionWith(held);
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
        bool drew;                   // this PC only drew the knife till now (the host judged)
        float takeUntil = -1f;       // it has just become the judge: till then it looks for a pawn on the blade (TakeOver),
        long takeStroke;             // but not once the next stroke has begun: whoever that one meets is its own

        public int Index => index;
        public int Hits { get; private set; }
        public int Wedged { get; private set; }     // pawns caught on the blade, all told
        public int ShakenOff { get; private set; }  // of them, shaken off at the pause's top
        public bool Holding => pins.Count > 0;
        // R1097 12-20 (its sounds): on this PC (the judging one) - whom a stroke grazed (0) or wedged (1), and who was
        // shaken off at the pause's top (2), and where.
        public event Action<Component, Vector3, int> Struck;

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
            if (!ObstacleClock.Authority) { drew = true; return; }
            double now = ObstacleClock.Now + phase;
            int state = T.Knife(index, now, out float x, out float h);
            if (drew) { drew = false; takeUntil = Time.time + .25f; takeStroke = T.KnifeStroke(index, now); }
            if (Time.time < takeUntil && T.KnifeStroke(index, now) == takeStroke) TakeOver(now, x, h);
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
                if (actor.gameObject != null) Struck?.Invoke(actor.gameObject.transform, actor.Position, 0);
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

        // R1194: the host left with a pawn wedged on this knife. The joint that held it was on the host's PC alone, and here the
        // pawn's body and the blade stand in each other: the blade threw it out at once. So the first steps this PC judges, a pawn
        // with its hips at the blade's foot while the knife carries (the strokes, the climb after them) is wedged here again,
        // before the two meet. It is the same ride: nothing is counted, nothing is heard. (The blade comes down 0.2 m a physics
        // step and catches from the step before: a wedged pawn's hips hang up to half a metre under its edge, 0.26 to 0.45 m in
        // the online check. One that stands under a blade held up is further down.)
        void TakeOver(double now, float x, float h)
        {
            if (T.Mod(now - T.ChopAt[index], T.ChopCycle) >= T.ChopBusy + .3f * T.ChopPause - .05f) return;
            Vector3 foot = StartPosition + StartRotation * new Vector3(x - T.ChopX0[index], h, 0f);
            foreach (var driver in YardKit.CharactersNear(foot, T.ChopBlade * .5f + .5f))
            {
                if (driver.FollowTarget == null || PinOf(driver) != null || !OnTheEdge(driver, x)) continue;
                float up = (Quaternion.Inverse(StartRotation) * (driver.FollowTarget.position - foot)).y;
                if (up > -.55f && up < .6f) Wedge(driver, now, true);
            }
        }

        bool Wedge(ICharacterDriver driver, double now, bool again = false)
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
            if (again) return true;
            Wedged++;
            Struck?.Invoke(owner, body.position, 1);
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
                if (state == 0 && h >= T.ChopHighH - .05f)
                {
                    Vector3 at = pin.body.position;
                    Drop(pin, true);
                    ShakenOff++;
                    Struck?.Invoke(hipsOwner, at, 2);
                }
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
        // R1097 12-20 (its sounds): on this PC (the judging one) - whom the flick tossed, and where.
        public event Action<Component, Vector3> Flung;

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
                if (actor.gameObject != null) Flung?.Invoke(actor.gameObject.transform, actor.Position);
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
