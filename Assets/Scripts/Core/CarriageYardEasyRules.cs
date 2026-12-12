using System;

namespace ChessFight.Network
{
    // R1057 (the user's pick of R1055, 2026-12-12 "이대로 짓기"; R1055 was their words of that day: "대계단의 계단처럼 장애물만
    // 없으면 쉽게 건널 수 있는 구간은 굳이 추가적으로 다리를 놓거나 하지 않아도 돼. 배 다리처럼 장애물이 멈춘다고 해서 쉽게
    // 건너지 못하는 곳들을 위주로 기획하면 돼"): the Royal Carriage Yard's easy way where stopping a beat's obstacle is not
    // enough (beats 2, 6 and 8 of Docs/PawnRush/PAWN_RUSH_RELIEF_WAYS_V3_PROPOSAL.md), worked out from numbers alone so
    // every PC moves it alike from the shared obstacle clock and the Core tests check it without Unity:
    //
    //   the giant waterwheel   the miller turns the flume's water aside and the wheel runs down to a stop (Brake: an even
    //                          slowing) at the next angle where its six spokes stand clear of both walkways, 30 degrees
    //                          either side of straight down; step boards are let down over the walkways' 3.4 m gap.
    //   the loft hoists        the pallets sit 4 s at each end instead of 2.2 (SortingYardRules.Eased).
    //   the lifting waterwheel a noria: it runs down to a stop and from then on turns a quarter turn at a time (Move s) and
    //                          stands (Dwell s). Four buckets hang level from pins on its rim between two paddles; each
    //                          stop brings one to the basin's edge (boarding: its floor 3 cm over the quay, its near gate
    //                          let down into the water) and the one opposite to the landing (its floor 0.15 m under the
    //                          landing, a step up, its front gate let down under its floor and left down on the way down,
    //                          so nothing of it rises past the landing's edge). The buckets come up out of the water: each
    //                          waits on the bottom until its bar comes round and lifts it (Pivot, Picked). Its moves keep
    //                          to whole rounds of the shared clock, so every PC's noria is the same sight (NoriaFrom).
    //
    // Angles are degrees, a wheel's "angle" its turn about its axle as its Obstacle.Evaluate takes it (the lifting wheel:
    // about +x, positive carrying the top towards the landing; a bar's place is measured from the top the same way).
    public static class CarriageYardEasyRules
    {
        static double Clamp01(double u) => u < 0.0 ? 0.0 : u > 1.0 ? 1.0 : u;

        // Smoothstep: 0 -> 1 with no speed at either end.
        public static double Smooth(double u)
        {
            u = Clamp01(u);
            return u * u * (3.0 - 2.0 * u);
        }

        // ------------------------------------------------------------------ a wheel running down to a stop

        public struct Brake
        {
            public double From;      // the obstacle clock (s) it starts slowing
            public double Angle0;    // its angle then (unwrapped: speed x time, as it turned)
            public double Speed;     // degrees a second it turned at, signed
            public double Stop;      // the angle it stops at (unwrapped)
            public double Seconds;   // how long it takes, slowing evenly
        }

        // A wheel turning at `speed` from `from` on slows evenly to a stop at the first angle offset + k step at least
        // `least` degrees further on its way.
        public static Brake BrakeTo(double from, double speed, double step, double offset, double least)
        {
            double angle0 = speed * from, dir = speed >= 0.0 ? 1.0 : -1.0;
            double target = angle0 + dir * least;
            double k = dir > 0.0 ? Math.Ceiling((target - offset) / step) : Math.Floor((target - offset) / step);
            double stop = offset + k * step;
            double rate = Math.Abs(speed);
            double seconds = rate > 1e-6 ? 2.0 * Math.Abs(stop - angle0) / rate : 0.0;
            return new Brake { From = from, Angle0 = angle0, Speed = speed, Stop = stop, Seconds = seconds };
        }

        public static double Stopped(in Brake b) => b.From + b.Seconds;

        public static double Angle(in Brake b, double time)
        {
            if (time <= b.From) return b.Speed * time;
            double t = time - b.From;
            if (t >= b.Seconds) return b.Stop;
            return b.Angle0 + b.Speed * t - b.Speed * t * t / (2.0 * b.Seconds);
        }

        public static double Rate(in Brake b, double time)
        {
            if (time <= b.From) return b.Speed;
            double t = time - b.From;
            return t >= b.Seconds ? 0.0 : b.Speed * (1.0 - t / b.Seconds);
        }

        // ------------------------------------------------------------------ the giant waterwheel (beat 2)

        // HorizontalWaterwheel's spokes are i x 60 degrees round from straight up: at a turn of 30 + k 60 two of them
        // stand 30 degrees either side of straight down and cross the walkways' deck (5.27 m under the axle) at x
        // +-3.04 (their width there 2.78 .. 3.30), the next pair lies level at the axle's height, and the step boards
        // (x 3.45 .. 6.2 either side) pass through the holes between them. At least GiantLeast degrees of slowing:
        // 2.7 .. 10.7 s from 15 degrees a second.
        public const double GiantStep = 60.0, GiantStopAt = 30.0, GiantLeast = 20.0;
        // RoyalCarriageYard.Canal(): the walkways from x 3.0 to 6.2 a side, their deck 5.27 m under the axle; the boards.
        public const double GiantDeckBelow = 5.27, GiantWalkInner = 3.0, GiantWalkOuter = 6.2, GiantBoardInner = 3.45;
        public const double GiantSpokeFrom = 1.0, GiantSpokeTo = 8.5, GiantSpokeHalf = .225, GiantFrameInside = 8.4;

        public static Brake GiantBrake(double from, double speed) => BrakeTo(from, speed, GiantStep, GiantStopAt, GiantLeast);

        // ------------------------------------------------------------------ the lifting waterwheel as a noria (beat 8)

        public struct Noria
        {
            public Brake Brake;                 // to the first stop
            public double Step, Move, Dwell;    // degrees a move turns, s a move takes, s it stands (the first stop: longer)
            public double Moves;                // the clock its first move starts: a whole number of rounds (Dwell + Move)
        }

        public const int Buckets = 4;
        public const double NoriaStep = 90.0, NoriaMove = 3.5, NoriaDwell = 4.0, NoriaLeast = 40.0;
        // Bucket 0's bar from paddle 0 (VerticalWaterwheel's paddles are 45 degrees apart), a little nearer it than the next
        // one: half way (22.5) the front gate, let down under the bucket at the landing, met the paddle ahead (the test: 0.2 m
        // and more off every paddle from 18.5).
        public const double BarLocal = 18.5;

        // The site in the wheel's frame (y up, z the way on), RoyalCarriageYard.Lifts() less the axle (0, 4.6, 161 in the
        // yard's own frame): the basin's edge and the quay's floor, the landing's edge, underside and top, its gold trim,
        // the cliff, the water, the basin's bed.
        public const double QuayZ = -4.15, QuayY = -4.6;
        public const double LandingZ = 4.4, LandingBottom = 3.1, LandingTop = 3.4;
        public const double TrimZ = 4.35, TrimBottom = 3.08, TrimTop = 3.2;
        public const double CliffZ = 6.0, WaterY = -5.1, BedY = -7.6;

        // A bucket: its floor 3 cm over the quay to board and StepUp under the landing at the exit, QuayGap and LandingGap
        // off their edges; its pins Across from the axle's line at both (a choice: a bucket 1.33 m long). 2.3 m across
        // (HalfWidth), between the wheel's rims (the model's inside faces 1.22 out); its floor Floor thick, its walls
        // Wall high. Its sides stand full height from its near end to NotchFrom, NotchHigh from there to SideTo (round the
        // pins), and the front gate's sides from SideTo on: higher than that they would catch the landing's edge and its gold
        // trim on the way down from the exit (the test). The landing 0.3 m off: nearer, the floor's front edge grazes the trim
        // going down and the bucket the cliff at the axle's height.
        public const double BoardRise = .03, StepUp = .15, QuayGap = .12, LandingGap = .3, Across = 3.4;
        public const double Floor = .08, Wall = 1.0, HalfWidth = 1.15, Board = .06;
        public const double NotchFrom = -.1, NotchHigh = .75, SideTo = .05;
        // The bar's height over the axle at the exit (under it at boarding), the pins over the bucket's floor, its ends
        // from the pins, the bars' radius, where a bar stands to board (degrees from the top, the way the top moves).
        public static readonly double Up = (LandingTop - StepUp - (QuayY + BoardRise)) * .5;
        public static readonly double Hang = -Up - (QuayY + BoardRise);
        public static readonly double Near = -QuayZ - QuayGap - Across;
        public static readonly double Far = LandingZ - LandingGap - Across;
        public static readonly double BarRadius = Math.Sqrt(Across * Across + Up * Up);
        public static readonly double Boarding = 180.0 + Math.Atan2(Across, Up) * 180.0 / Math.PI;
        public static double Exit => Boarding - 180.0;

        // Before its bar comes for it a bucket waits on the bottom under the axle, Sink lower than it would hang there (deep
        // enough that the paddle ahead of its bar passes over it), out of sight; the bar takes it up as it comes round from PickFrom to PickTo degrees from the top (out of the water as it
        // passes under) - the first time it gets to PickTo at least PickLeast degrees after the noria began, from where it
        // is then if that is past PickFrom. So whichever bar the first stop brings to the boarding station (40 degrees and
        // more from where it was) has its bucket by then.
        public const double PickFrom = 145.0, PickTo = 205.0, PickLeast = 20.0, Sink = 1.3;
        // Gates: GateSeconds to let down or raise; the front one rises FrontRiseAt into the stop after the exit. Whoever is
        // still in a bucket in the last PushLast s at the exit, or PushLate s into the move after it, is pushed off onto
        // the landing.
        public const double GateSeconds = .6, FrontRiseAt = .5, PushLast = .35, PushLate = 1.2;

        // The noria from `from` on, for a wheel that turned at `speed` (28 degrees a second): its first stop has bucket 0's
        // bar, so every bar, at a station. It stands there Dwell s and more, to the first whole round of the clock: from
        // then on every PC's noria moves at the same moments. Each PC starts its own from the moment it gave the easy way
        // (a snapshot apart), so two may stop at stops a quarter turn apart - with eight paddles and four buckets the same
        // sight - and one may start moving a round after the other; once both move they show the same wheel.
        public static Noria NoriaFrom(double from, double speed)
        {
            var n = new Noria
            {
                Brake = BrakeTo(from, speed, NoriaStep, Boarding - BarLocal, NoriaLeast),
                Step = NoriaStep, Move = NoriaMove, Dwell = NoriaDwell,
            };
            double round = Round(n);
            n.Moves = Math.Ceiling((Stopped(n.Brake) + n.Dwell) / round) * round;
            return n;
        }

        public static double Round(in Noria n) => Math.Max(.1, n.Dwell + n.Move);
        public static double FirstStop(in Noria n) => Stopped(n.Brake);

        // When stop `stop` (0 the first) starts, and when the move after it does.
        public static double StopStart(in Noria n, long stop) => stop <= 0 ? FirstStop(n) : n.Moves + (stop - 1) * Round(n) + n.Move;
        public static double StopEnd(in Noria n, long stop) => n.Moves + Math.Max(0, stop) * Round(n);

        public static double Angle(in Noria n, double time)
        {
            if (time < n.Moves) return time < FirstStop(n) ? Angle(n.Brake, time) : n.Brake.Stop;
            double round = Round(n), u = time - n.Moves;
            double k = Math.Floor(u / round), f = u - k * round;
            double at = n.Brake.Stop + k * n.Step;
            return f >= n.Move ? at + n.Step : at + n.Step * Smooth(f / n.Move);
        }

        // The stop the wheel stands at or last left (0 the first), the seconds since it got there and the seconds it still
        // stands there (below 0 once it has moved on); -1 while it runs down to the first.
        public static long StopAt(in Noria n, double time, out double into, out double left)
        {
            double s0 = FirstStop(n);
            if (time < s0)
            {
                into = time - n.Brake.From;
                left = s0 - time;
                return -1;
            }
            long k = time < n.Moves + n.Move ? 0 : (long)Math.Floor((time - n.Moves - n.Move) / Round(n)) + 1;
            into = time - StopStart(n, k);
            left = StopEnd(n, k) - time;
            return k;
        }

        public static double BarLocalOf(int bucket) => BarLocal + bucket * 360.0 / Buckets;

        // Bucket `bucket`'s bar, degrees from the top the way the top moves.
        public static double BarAngle(in Noria n, int bucket, double time) => BarLocalOf(bucket) + Angle(n, time);

        // Where bucket `bucket` is at stop `stop`: 0 boarding at the basin's edge, 1 half way up, 2 at the landing, 3 low
        // on the far side.
        public static int Station(in Noria n, int bucket, long stop)
        {
            double bar = BarLocalOf(bucket) + n.Brake.Stop + stop * n.Step;
            long j = (long)Math.Round((bar - Boarding) / n.Step);
            return (int)(((j % 4) + 4) % 4);
        }

        // The wheel's angles bucket `bucket`'s bar takes it up between.
        public static double PickEnd(in Noria n, int bucket)
        {
            double first = PickTo - BarLocalOf(bucket), from = n.Brake.Angle0 + PickLeast;
            return first + 360.0 * Math.Ceiling((from - first) / 360.0);
        }

        public static double PickStart(in Noria n, int bucket) => Math.Max(n.Brake.Angle0, PickEnd(n, bucket) - (PickTo - PickFrom));

        // How far bucket `bucket` has come from the bottom to its bar (0 waiting, 1 hung).
        public static double Picked(in Noria n, int bucket, double time)
        {
            double a = PickStart(n, bucket), b = PickEnd(n, bucket);
            return Smooth((Angle(n, time) - a) / Math.Max(1e-6, b - a));
        }

        public static bool HungBy(in Noria n, int bucket, double time) => Angle(n, time) >= PickEnd(n, bucket);

        // Bucket `bucket`'s pins (y, z) in the wheel's frame. It hangs level: its floor's top is Hang under them.
        public static void Pivot(in Noria n, int bucket, double time, out double y, out double z)
        {
            double bar = BarAngle(n, bucket, time) * Math.PI / 180.0;
            double hy = BarRadius * Math.Cos(bar), hz = BarRadius * Math.Sin(bar);
            double wy = -BarRadius - Sink, p = Picked(n, bucket, time);
            y = wy + (hy - wy) * p;
            z = hz * p;
        }

        // How far down (0 shut .. 1 let down) bucket `bucket`'s near gate is: through its stops at the boarding station
        // (let down as it stops, raised in its last GateSeconds).
        public static double NearGate(in Noria n, int bucket, double time)
        {
            long s = StopAt(n, time, out double into, out double left);
            if (s < 0 || left <= 0.0 || Station(n, bucket, s) != 0 || !HungBy(n, bucket, StopStart(n, s))) return 0.0;
            return Smooth(into / GateSeconds) * Smooth(left / GateSeconds);
        }

        // How far down its front gate is: let down as it stops at the landing, down on the way down, raised at the stop
        // after.
        public static double FrontGate(in Noria n, int bucket, double time)
        {
            long s = StopAt(n, time, out double into, out _);
            if (s < 0) return 0.0;
            int station = Station(n, bucket, s);
            if (station == 2) return HungBy(n, bucket, StopStart(n, s)) ? Smooth(into / GateSeconds) : 0.0;
            if (station == 3 && s >= 1 && HungBy(n, bucket, StopStart(n, s - 1)))
                return 1.0 - Smooth((into - FrontRiseAt) / GateSeconds);
            return 0.0;
        }

        // Whoever is still in bucket `bucket` now is pushed off onto the landing.
        public static bool PushOut(in Noria n, int bucket, double time)
        {
            long s = StopAt(n, time, out _, out double left);
            if (s < 0 || Station(n, bucket, s) != 2 || !HungBy(n, bucket, StopStart(n, s))) return false;
            return left <= PushLast && left >= -PushLate;
        }

        // Whether bucket `bucket` stands at the boarding station with its near gate down, and for how much longer (s).
        public static double BoardingFor(in Noria n, int bucket, double time)
        {
            long s = StopAt(n, time, out _, out double left);
            if (s < 0 || left <= GateSeconds || Station(n, bucket, s) != 0 || !HungBy(n, bucket, StopStart(n, s))) return 0.0;
            return left - GateSeconds;
        }
    }
}
