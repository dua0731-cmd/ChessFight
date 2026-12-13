using System;
using System.Collections.Generic;

namespace ChessFight.Network
{
    // R1059 (the user's pick of R1055, 2026-12-12 "이대로 짓기"; R1055 was their words of that day: "대계단의 계단처럼 장애물만
    // 없으면 쉽게 건널 수 있는 구간은 굳이 추가적으로 다리를 놓거나 하지 않아도 돼. 배 다리처럼 장애물이 멈춘다고 해서 쉽게
    // 건너지 못하는 곳들을 위주로 기획하면 돼"): the grand banquet hall's easy way where stopping a beat's obstacle is not
    // enough (beats 1 and 3 - 7 of Docs/PawnRush/PAWN_RUSH_RELIEF_WAYS_V3_PROPOSAL.md; beat 2, the tablecloth trick, just
    // ends as before). Worked out from numbers alone so the Core tests check it without Unity. The hall's carriers keep
    // going and carry gently instead:
    //
    //   1 the waiters     walk a gap (7.25 m) and stand, every 6.6 s - one stands at the counter's edge with his tray
    //                     level with it, one beside the long table with his tray lifted to the table's height (Waiter).
    //   3 the cloche      stand open 6 s at the table and 6 s at the dais instead of 3 and 2.6 (Lift).
    //     lifts
    //   4 the waltz       the whole floor eases to a stand whenever a queen stands still at the dais's boarding place or
    //                     at the rostrum, and stands there 2.6 s while a gold gate on her shoulders is let down over the
    //                     gap (Waltz); a gold rail round her shoulders keeps whoever rides from falling.
    //   6 the fountain    wafers come out of the chocolate and wind up round the three tiers, and a sugar spiral goes on
    //                     from the top to the loft (FountainWay).
    //   7 the chandeliers every swing stops 2.5 s at each end, where a rider changes ropes (Swing).
    //
    // (Beat 5, the kettledrums, aims each throw at the big drum's middle: a flag on its LaunchPad, nothing to work out.)
    //
    // The rule for every carrier: each PC switches from the plain cycle to the easy one at the first moment, at or after
    // the relief reaches it, when the two agree in place and speed (a "seam"); the easy cycle is fixed on the shared clock,
    // so once every PC has switched they all show the same - the waiters and the waltz's couples, alike to look at, may
    // stand in each other's places on two PCs that switched a seam apart. Section frame (GrandBanquetHallBuilder's): x
    // east, z north, y up; the fountain's angles clockwise from +z seen from above.
    public static class BanquetEasyRules
    {
        static double Clamp01(double u) => u < 0.0 ? 0.0 : u > 1.0 ? 1.0 : u;

        // 0 -> 1 with no speed at either end.
        public static double Ease(double u) => .5 * (1.0 - Math.Cos(Math.PI * Clamp01(u)));

        static double Mod(double a, double m)
        {
            double r = a % m;
            return r < 0.0 ? r + m : r;
        }

        // ------------------------------------------------------------------ 1. the waiters

        // GrandBanquetHallBuilder's parade: four waiters a gap apart on a 29 m lane at 2.2 m/s.
        public const double WaiterSpeed = 2.2, WaiterLane = 29.0, WaiterGap = WaiterLane / 4.0;
        // A walk of a gap (a cosine ease: 3.0 m/s at its middle, 2.5 m/s2 at its ends), then he stands out the cycle.
        public const double WaiterWalk = 3.8;
        public static double WaiterCycle => 2.0 * WaiterGap / WaiterSpeed;        // 6.59 s: half the parade's pace
        // Where they stand, metres along the lane (+ a gap at a time): 0.25 (in the kitchen's doorway), 7.5 (the tray's
        // middle at z 8, the counter's), 14.75, 22.0 (z 22.5, beside the long table).
        public const double WaiterStand = .25, CounterStand = 7.5, TableStand = 22.0;
        // The tray goes up to the table's height (2.4 -> 4.4 m) over the last TrayLiftSeconds of the walk to the table's
        // stand, and down over the first of the walk on - down before the pantry's door (z 26).
        public const double TrayLift = 2.0, TrayLiftSeconds = 1.25;

        // The parade's first seam at or after `relief`: every waiter a gap short of a stand (so his first walk ends at one),
        // on every second such moment (so the walks and the stands keep the same time on every PC).
        public static double WaiterFrom(double relief, double speed = WaiterSpeed, double gap = WaiterGap, double stand = WaiterStand)
        {
            double first = stand / speed, cycle = 2.0 * gap / speed;
            return first + cycle * Math.Ceiling((relief - first) / cycle - 1e-9);
        }

        // 0 -> 1 from `a` (the speed at the start, in walks a walk) to rest: the first walk, from the parade's pace.
        public static double Hermite(double u, double a)
        {
            u = Clamp01(u);
            return a * u + (3.0 - 2.0 * a) * u * u + (a - 2.0) * u * u * u;
        }

        // How far a waiter has walked at `time` (metres, not wrapped: `offset` + speed x time before `from`) and how high
        // his tray is lifted (0 .. TrayLift).
        public static double WaiterWalked(double time, double from, double offset, out double lift,
                                          double speed = WaiterSpeed, double gap = WaiterGap, double lane = WaiterLane)
        {
            lift = 0.0;
            if (time < from) return offset + speed * time;
            double cycle = 2.0 * gap / speed, d = time - from;
            long n = (long)Math.Floor(d / cycle);
            double u = d - n * cycle;
            double start = offset + speed * from;   // a gap short of a stand, at the parade's pace
            double part = u >= WaiterWalk ? 1.0 : n == 0 ? Hermite(u / WaiterWalk, speed * WaiterWalk / gap) : Ease(u / WaiterWalk);
            double to = Mod(start + gap * (n + 1), lane), from0 = Mod(start + gap * n, lane);
            if (Math.Abs(to - TableStand) < .01)
                lift = TrayLift * (u >= WaiterWalk ? 1.0 : Ease((u - (WaiterWalk - TrayLiftSeconds)) / TrayLiftSeconds));
            else if (n > 0 && Math.Abs(from0 - TableStand) < .01 && u < TrayLiftSeconds)
                lift = TrayLift * (1.0 - Ease(u / TrayLiftSeconds));
            return start + gap * (n + part);
        }

        // ------------------------------------------------------------------ 3. the cloche lifts

        // ClocheLift's cycle: open at the table (board) -> the cloche shuts -> both rise -> it lifts off at the dais ->
        // open there (top) -> it shuts -> both go down -> it lifts off at the table.
        public const double LiftBoard = 3.0, LiftTop = 2.6, LiftShut = .6, LiftUp = 2.2, EasyLiftBoard = 6.0, EasyLiftTop = 6.0;

        public static double LiftPeriod(double board, double top) => board + 3.0 * LiftShut + 2.0 * LiftUp + top + LiftShut;

        // The platter's height over the table and the cloche's over the platter (0 shut, `open` lifted off), `u` seconds
        // into the cycle. A cosine ease: 5.9 m in 2.2 s starts and stops at 6 m/s2, under gravity.
        public static void LiftHeights(double u, double board, double top, double rise, double open, out double platter, out double cloche)
        {
            double period = LiftPeriod(board, top), t = Mod(u, period);
            platter = 0.0;
            cloche = open;
            if (t < board) return;                                                              // open at the table
            t -= board;
            if (t < LiftShut) { cloche = open * (1.0 - Ease(t / LiftShut)); return; }            // shuts
            t -= LiftShut;
            cloche = 0.0;
            if (t < LiftUp) { platter = rise * Ease(t / LiftUp); return; }                      // rises
            t -= LiftUp;
            platter = rise;
            if (t < LiftShut) { cloche = open * Ease(t / LiftShut); return; }                   // lifts off at the dais
            t -= LiftShut;
            if (t < top) { cloche = open; return; }                                             // out onto the dais
            t -= top;
            if (t < LiftShut) { cloche = open * (1.0 - Ease(t / LiftShut)); return; }           // shuts
            t -= LiftShut;
            if (t < LiftUp) { platter = rise * (1.0 - Ease(t / LiftUp)); return; }              // goes down
            t -= LiftUp;
            platter = 0.0;
            cloche = open * Ease(t / LiftShut);                                                 // lifts off at the table
        }

        // The lift's first seam at or after `relief`: a moment when both cycles stand open at the same level - at the
        // table (both boarding) or at the dais (both at the top).
        public static double LiftFrom(double relief, double delay, double easyDelay,
                                      double board = LiftBoard, double top = LiftTop, double easyBoard = EasyLiftBoard, double easyTop = EasyLiftTop)
        {
            double period = LiftPeriod(board, top), easy = LiftPeriod(easyBoard, easyTop);
            long k = (long)Math.Floor((relief - delay) / period);
            for (int i = 0; i < 64; i++, k++)
            {
                double a = delay + k * period;
                for (int w = 0; w < 2; w++)
                {
                    double s = a + (w == 0 ? 0.0 : board + 2.0 * LiftShut + LiftUp), e = s + (w == 0 ? board : top);
                    double at = w == 0 ? 0.0 : easyBoard + 2.0 * LiftShut + LiftUp, length = w == 0 ? easyBoard : easyTop;
                    long j = (long)Math.Floor((s - easyDelay - at) / easy);
                    for (int m = 0; m < 2; m++, j++)
                    {
                        double s2 = easyDelay + at + j * easy, e2 = s2 + length;
                        double from = Math.Max(Math.Max(s, s2), relief), to = Math.Min(e, e2);
                        if (to - from > .01) return from;
                    }
                }
            }
            return relief + period;
        }

        // ------------------------------------------------------------------ 4. the waltz

        // The floor eases to a stand over WaltzEase seconds (a cosine: it covers half that of the dance) and away again; a
        // gate on the standing queen's shoulders folds down over the gap in the last GateFold seconds of the easing and back
        // up in the first of the going.
        public const double WaltzEase = .8, GateFold = .4;

        // How long it stands at each stop: a dance period (a queen at the boarding place to the next) takes two of the clock.
        public static double WaltzHold(double period) => .5 * period - WaltzEase;

        // The waltz's first seam at or after `relief`: WaltzEase / 2 before a queen stands at the boarding place, on every
        // second such moment. `period` must be the couples' Lap / Couples worked out in double from the very Lap the poses
        // are reduced by (BanquetWaltz.Pose) - on the shared clock, near 1.7e9 s, anything else drifts off their stops.
        public static double WaltzFrom(double relief, double period)
        {
            double c0 = -.5 * WaltzEase, cycle = 2.0 * period;
            return c0 + cycle * Math.Ceiling((relief - c0) / cycle - 1e-9);
        }

        // The dance's time at `time` (what BanquetWaltz.Pose takes): the clock before `from`, then a dance period every two
        // of the clock, standing at the boarding stop (0 mod period) and at the rostrum's (`alight` mod period).
        public static double WaltzDance(double time, double from, double period, double alight)
        {
            if (time < from) return time;
            double cycle = 2.0 * period, d = time - from;
            long n = (long)Math.Floor(d / cycle);
            return from + n * period + WaltzGone(d - n * cycle, period, alight);
        }

        // How much dance (seconds) a cycle has gone `u` seconds of the clock into it. A cycle starts WaltzEase / 2 of
        // dance before the boarding stop: ease in, stand, ease out, dance to the rostrum's stop, ease in, stand, ease out,
        // dance on.
        static double WaltzGone(double u, double P, double A)
        {
            double E = WaltzEase, H = WaltzHold(P);
            if (u < E) return Slow(u, E);
            u -= E;
            if (u < H) return .5 * E;
            u -= H;
            if (u < E) return .5 * E + Away(u, E);
            u -= E;
            if (u < A - E) return E + u;
            u -= A - E;
            if (u < E) return A + Slow(u, E);
            u -= E;
            if (u < H) return A + .5 * E;
            u -= H;
            if (u < E) return A + .5 * E + Away(u, E);
            u -= E;
            return A + E + u;
        }

        // From the dance's pace to a stand over `e` (a cosine): covers e / 2. And from a stand to its pace.
        static double Slow(double u, double e) => .5 * u + e / (2.0 * Math.PI) * Math.Sin(Math.PI * u / e);
        static double Away(double u, double e) => .5 * u - e / (2.0 * Math.PI) * Math.Sin(Math.PI * u / e);

        // How far the gates are let down at `time` (0 up .. 1 down over the gap) and at which stop (0 the boarding place,
        // 1 the rostrum; -1 none). Only the queen standing at that stop lets hers down.
        public static double WaltzGate(double time, double from, double period, double alight, out int stop)
        {
            stop = -1;
            if (time < from) return 0.0;
            double E = WaltzEase, H = WaltzHold(period), u = Mod(time - from, 2.0 * period);
            double[] starts = { 0.0, alight + E + H };
            for (int s = 0; s < 2; s++)
            {
                double v = u - starts[s];
                if (v < E - GateFold || v >= E + H + GateFold) continue;
                stop = s;
                if (v < E) return Ease((v - (E - GateFold)) / GateFold);
                if (v < E + H) return 1.0;
                return 1.0 - Ease((v - E - H) / GateFold);
            }
            return 0.0;
        }

        // Seconds from `time` to the next moment a gate at `stop` is fully down (0 while one is), the waltz eased.
        public static double WaltzWait(double time, double from, double period, double alight, int stop)
        {
            double E = WaltzEase, H = WaltzHold(period), cycle = 2.0 * period;
            if (time < from) time = from;
            double u = Mod(time - from, cycle), down = (stop == 0 ? 0.0 : alight + E + H) + E;
            double v = u - down;
            if (v >= 0.0 && v < H) return 0.0;
            return Mod(down - u, cycle);
        }

        // Which couple stands at a stop at dance time `dance` (BanquetWaltz: couple 0's queen at the boarding place at 0,
        // at the rostrum at `alight`; couple i one stop ahead of couple i - 1).
        public static int WaltzCoupleAt(double dance, double period, double at, int couples)
        {
            long k = (long)Math.Round((dance - at) / period);
            long c = -k % couples;
            return (int)(c < 0 ? c + couples : c);
        }

        // ------------------------------------------------------------------ 7. the chandeliers

        // RopeLine's swing is sin(2 pi (t + phase) / period) of its 40 degrees. Held, it stops ChandelierHold seconds at
        // each end and swings between them as before: a cycle of period + 2 holds. Ranks and lines that swung half a
        // period apart are half a held cycle apart, so a rope stands at its far end while the next stands at its near end
        // over the same candle beam.
        public const double ChandelierHold = 2.5;

        // -1 .. 1 of the swing at `time` + `phase` (held), and its rate a second.
        public static double HeldSwing(double time, double period, double phase, out double rate, double hold = ChandelierHold)
        {
            double cycle = period + 2.0 * hold, u = Mod(time + phase, cycle), w = 2.0 * Math.PI / period;
            rate = 0.0;
            if (u < .5 * period)
            {
                double a = w * (u - .25 * period);
                rate = w * Math.Cos(a);
                return Math.Sin(a);
            }
            if (u < .5 * period + hold) return 1.0;
            if (u < period + hold)
            {
                double a = w * (u - hold - .25 * period);
                rate = w * Math.Cos(a);
                return Math.Sin(a);
            }
            return -1.0;
        }

        // The held swing's phase for a rope whose plain swing has `phase` (0 or half a period).
        public static double HeldPhase(double phase, double period, double hold = ChandelierHold) =>
            phase / period * (period + 2.0 * hold);

        // The rope's first seam at or after `relief`: an end of its plain swing that falls in the held swing's hold at the
        // same end.
        public static double HoldFrom(double relief, double period, double phase, double heldPhase, double hold = ChandelierHold)
        {
            double half = .5 * period, quarter = .25 * period, cycle = period + 2.0 * hold;
            long k = (long)Math.Ceiling((relief + phase - quarter) / half - 1e-9);
            for (int i = 0; i < 16; i++, k++)
            {
                double t = quarter + k * half - phase;
                bool far = (k & 1L) == 0;
                double u = Mod(t + heldPhase, cycle);
                double s = far ? .5 * period : period + hold;
                if (u >= s - 1e-6 && u < s + hold - .05) return t;
            }
            return relief;
        }

        // ------------------------------------------------------------------ 6. the fountain's way

        // GrandBanquetHallBuilder's buffet and chocolate fountain (keep in step).
        public const double FountainX = -27.7, FountainZ = 9.2, BuffetY = 7.4, BowlR = 4.2, BowlTop = 7.9, LoftY = 20.0;
        public static readonly double[] TierR = { 3.3, 2.3, 1.3 };
        public static readonly double[] TierTop = { 10.733, 13.567, 16.4 };
        // The loft's face (LoftFaceY0 up to its top, a floor at LoftY; z LoftFaceZ0 - ScreenZ; the loft's floor south of it)
        // and the lamplighters' ladder hung on it.
        public const double LoftFaceZ0 = 5.6, LoftFaceZ1 = 6.0, LoftFaceY0 = 16.0, LadderX0 = -28.5, LadderX1 = -26.9, LadderZ1 = 6.4, LadderY0 = 15.4;

        // The way, leg by leg: a wafer ramp from the buffet's floor up the bowl's north side; three wafer spirals, each
        // round a tier on the top of the one under it (a wafer comes out of the chocolate as wide as that top leaves, 4 cm
        // off the tier's wall), up to its top; a sugar spiral from the top tier's top out to 3.3 m round and up to the
        // loft's height; a sugar landing south onto the loft.
        public const double RampFrom = 6.4, RampWide = 1.4, SugarR = 3.3, SugarWide = 1.0, Spiral3End = 950.0, SugarEnd = 1225.0, LandingZ = 5.0;
        public const double PieceDegrees = 9.0, PieceThick = .12, PieceTuck = .075, SugarOut = 45.0;
        public const double SugarRailH = 1.0;

        public struct Leg
        {
            public double From, To, Y0, Y1, Wide;   // degrees, metres
            public int Kind;                        // 0 wafer, 1 sugar
            public double Inner;                    // the wall it runs round (a tier's radius), 0 for none
        }

        public static readonly Leg[] Legs =
        {
            new Leg { From = 0.0, To = 225.0, Y0 = BowlTop, Y1 = 10.733, Wide = BowlR - 3.34, Kind = 0, Inner = 3.3 },
            new Leg { From = 225.0, To = 525.0, Y0 = 10.733, Y1 = 13.567, Wide = .94, Kind = 0, Inner = 2.3 },
            new Leg { From = 525.0, To = Spiral3End, Y0 = 13.567, Y1 = 16.4, Wide = .94, Kind = 0, Inner = 1.3 },
            new Leg { From = Spiral3End, To = SugarEnd, Y0 = 16.4, Y1 = LoftY, Wide = SugarWide, Kind = 1, Inner = 0.0 },
        };

        // The middle line's radius at `phi` on leg `leg`.
        public static double LegRadius(int leg, double phi)
        {
            switch (leg)
            {
                case 0: return 3.34 + .5 * (BowlR - 3.34);
                case 1: return 2.34 + .47;
                case 2: return 1.34 + .47;
                default:
                    double u = Clamp01((phi - Spiral3End) / SugarOut);
                    return 1.81 + (SugarR - 1.81) * u * u * (3.0 - 2.0 * u);
            }
        }

        public static void OnFountain(double phi, double r, out double x, out double z)
        {
            double a = phi * Math.PI / 180.0;
            x = FountainX + r * Math.Sin(a);
            z = FountainZ + r * Math.Cos(a);
        }

        // A straight slab of the way: its top's middle line from (X0, Y0, Z0) to (X1, Y1, Z1), Wide across, PieceThick
        // deep. Leg -1: the ramp onto the bowl; 4: the landing onto the loft.
        public struct Piece
        {
            public double X0, Y0, Z0, X1, Y1, Z1, Wide, Phi;
            public int Leg, Kind, Index;
            public double Inner;

            public double Length => Math.Sqrt((X1 - X0) * (X1 - X0) + (Y1 - Y0) * (Y1 - Y0) + (Z1 - Z0) * (Z1 - Z0));
            public double Run => Math.Sqrt((X1 - X0) * (X1 - X0) + (Z1 - Z0) * (Z1 - Z0));
            public double Slope => Math.Atan2(Math.Abs(Y1 - Y0), Run) * 180.0 / Math.PI;
        }

        // The whole way, from the buffet's floor to the loft's, slab by slab (the spirals' slabs extended PieceTuck at
        // each end, so they overlap and show no hairline). Each leg climbs evenly along its length.
        public static List<Piece> FountainWay()
        {
            var way = new List<Piece>();
            int index = 0;
            // The ramp: the bowl's north side, from the buffet's floor onto the bowl's top (a 0.5 m step) and over it to
            // the first spiral's middle line.
            double r0 = LegRadius(0, 0.0);
            way.Add(new Piece
            {
                X0 = FountainX, Y0 = BuffetY, Z0 = FountainZ + RampFrom, X1 = FountainX, Y1 = BowlTop, Z1 = FountainZ + BowlR - .05,
                Wide = RampWide, Leg = -1, Kind = 0, Index = index++, Phi = 0.0,
            });
            way.Add(new Piece
            {
                X0 = FountainX, Y0 = BowlTop, Z0 = FountainZ + BowlR - .05, X1 = FountainX, Y1 = BowlTop, Z1 = FountainZ + r0 - .3,
                Wide = RampWide, Leg = -1, Kind = 0, Index = index++, Phi = 0.0,
            });
            for (int l = 0; l < Legs.Length; l++)
            {
                var leg = Legs[l];
                int n = (int)Math.Ceiling((leg.To - leg.From) / PieceDegrees);
                // its length at each step, so it climbs evenly along it
                var at = new double[n + 1];
                var px = new double[n + 1];
                var pz = new double[n + 1];
                for (int i = 0; i <= n; i++)
                {
                    double phi = leg.From + (leg.To - leg.From) * i / n;
                    OnFountain(phi, LegRadius(l, phi), out px[i], out pz[i]);
                    if (i > 0) at[i] = at[i - 1] + Math.Sqrt((px[i] - px[i - 1]) * (px[i] - px[i - 1]) + (pz[i] - pz[i - 1]) * (pz[i] - pz[i - 1]));
                }
                for (int i = 0; i < n; i++)
                {
                    double ya = leg.Y0 + (leg.Y1 - leg.Y0) * at[i] / at[n], yb = leg.Y0 + (leg.Y1 - leg.Y0) * at[i + 1] / at[n];
                    double dx = px[i + 1] - px[i], dy = yb - ya, dz = pz[i + 1] - pz[i], len = Math.Sqrt(dx * dx + dy * dy + dz * dz);
                    double tx = dx / len, ty = dy / len, tz = dz / len;
                    double tuck0 = i == 0 && l == 0 ? 0.0 : PieceTuck, tuck1 = i == n - 1 && l == Legs.Length - 1 ? 0.0 : PieceTuck;
                    way.Add(new Piece
                    {
                        X0 = px[i] - tx * tuck0, Y0 = ya - ty * tuck0, Z0 = pz[i] - tz * tuck0,
                        X1 = px[i + 1] + tx * tuck1, Y1 = yb + ty * tuck1, Z1 = pz[i + 1] + tz * tuck1,
                        Wide = leg.Wide, Leg = l, Kind = leg.Kind, Index = index++, Inner = leg.Inner,
                        Phi = leg.From + (leg.To - leg.From) * (i + .5) / n,
                    });
                }
            }
            // The landing: from the sugar spiral's end, level, south onto the loft's floor.
            OnFountain(SugarEnd, SugarR, out double ex, out double ez);
            way.Add(new Piece
            {
                X0 = ex, Y0 = LoftY, Z0 = ez + .3, X1 = ex, Y1 = LoftY, Z1 = LandingZ,
                Wide = SugarWide + .2, Leg = 4, Kind = 1, Index = index, Phi = SugarEnd,
            });
            return way;
        }

        // Where a walker goes along the way (section frame, on its tops): the ramp's middle, each leg's middle line, a step
        // across from one leg's end onto the next (round the tier's top), the landing.
        public static List<double[]> FountainWalk(double step = .25)
        {
            var line = new List<double[]>();
            void Add(double x, double y, double z) => line.Add(new[] { x, y, z });
            for (double z = FountainZ + RampFrom - .2; z > FountainZ + LegRadius(0, 0.0); z -= step)
                Add(FountainX, BuffetY + (BowlTop - BuffetY) * Clamp01((FountainZ + RampFrom - z) / (RampFrom - BowlR + .05)), z);
            for (int l = 0; l < Legs.Length; l++)
            {
                var leg = Legs[l];
                // its length, to climb evenly
                int fine = 2000;
                double total = 0.0;
                OnFountain(leg.From, LegRadius(l, leg.From), out double lx, out double lz);
                var length = new double[fine + 1];
                for (int i = 1; i <= fine; i++)
                {
                    double phi = leg.From + (leg.To - leg.From) * i / fine;
                    OnFountain(phi, LegRadius(l, phi), out double x, out double z);
                    total += Math.Sqrt((x - lx) * (x - lx) + (z - lz) * (z - lz));
                    length[i] = total;
                    lx = x;
                    lz = z;
                }
                double next = 0.0;
                for (int i = 0; i <= fine; i++)
                {
                    if (length[i] < next && i < fine) continue;
                    double phi = leg.From + (leg.To - leg.From) * i / fine;
                    OnFountain(phi, LegRadius(l, phi), out double x, out double z);
                    Add(x, leg.Y0 + (leg.Y1 - leg.Y0) * length[i] / total, z);
                    next += step;
                }
                // across onto the next leg's line at the same angle (the tier's top under it)
                if (l + 1 < Legs.Length && Math.Abs(LegRadius(l, leg.To) - LegRadius(l + 1, leg.To)) > .01)
                {
                    double ra = LegRadius(l, leg.To), rb = LegRadius(l + 1, leg.To);
                    for (double r = ra - step; r > rb; r -= step)
                    {
                        OnFountain(leg.To, r, out double x, out double z);
                        Add(x, leg.Y1, z);
                    }
                }
            }
            OnFountain(SugarEnd, SugarR, out double ex, out double ez);
            for (double z = ez - step; z > LandingZ + .3; z -= step) Add(ex, LoftY, z);
            return line;
        }
    }
}
