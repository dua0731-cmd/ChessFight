using System;

namespace ChessFight.NetSim
{
    /// <summary>
    /// One home's line in one direction, by the study's grades (GLOBAL_LATENCY_STUDY 2.5, 5.3): 1 a wire, 2 a quiet 5 GHz, 3 one
    /// with neighbours, 4 a crowded Wi-Fi, 5 a full channel or 4G on the move. It is always a little uneven (packets close
    /// together are late together), over minutes more and less so; now and then it stops for a moment and lets go of all it
    /// held at once; and it loses packets a few at a time. The simulator the study used is gone: these numbers were set so that
    /// a leg's 99th percentile and loss are the table's in 5.3 and the picture of today comes out as in 6.4 and 7.2 (README).
    /// </summary>
    public sealed class Leg
    {
        // The wobble's 99th percentile (ms), stops a minute, their mean length (ms, over StopFrom), the share lost.
        static readonly double[] Wobble = { 0, 2.4, 8, 30, 84, 165 };
        static readonly double[] Stops = { 0, .4, .4, .9, 5, 10.5 };
        static readonly double[] StopMs = { 0, 120, 120, 110, 105, 210 };
        static readonly double[] Loss = { 0, .0001, .0004, .002, .01, .05 };
        const double StopFrom = 25, StopMost = 2000, Together = 45, WaveMs = 90000, LostTogether = 2.6;

        readonly Random dice;
        readonly int grade;
        readonly double phase;
        double lateness, at = double.NaN, stopFrom, stopTo;
        int losing;

        public Leg(int grade, int seed)
        {
            this.grade = grade;
            dice = new Random(seed);
            phase = dice.NextDouble();
            stopFrom = stopTo = NextStop(0);
        }

        /// <summary>A packet that goes in at <paramref name="ms"/> (never before the last one): how much longer than the quickest it
        /// takes; negative when it is lost.</summary>
        public double Late(double ms)
        {
            double keep = double.IsNaN(at) ? 0 : Math.Exp(-(ms - at) / Together);
            at = ms;
            lateness = lateness * keep + Math.Sqrt(1 - keep * keep) * Bell();
            double share = lateness / 2.576, wave = .7 + .6 * (.5 + .5 * Math.Sin(2 * Math.PI * (ms / WaveMs + phase)));
            double late = Math.Min(3, share * share) * Wobble[grade] * wave;
            while (ms >= stopTo && ms >= stopFrom)
            {
                stopFrom = NextStop(Math.Max(ms, stopTo));
                stopTo = stopFrom + Math.Min(StopMost, StopFrom + StopMs[grade] * Tail());
            }
            if (ms >= stopFrom) late += stopTo - ms;
            // As many of them together as the study's lines lose (2.6 on average; a wire's come one by one: the worse case).
            if (losing > 0) losing--;
            else if (dice.NextDouble() < Loss[grade] / LostTogether) losing = (int)(Math.Log(1 - dice.NextDouble()) / Math.Log(1 - 1 / LostTogether));
            else return late;
            return -1;
        }

        double NextStop(double ms) => ms + Tail() * 60000 / Stops[grade];
        double Tail() => -Math.Log(1 - dice.NextDouble());
        double Bell() => Math.Sqrt(-2 * Math.Log(1 - dice.NextDouble())) * Math.Cos(2 * Math.PI * dice.NextDouble());
    }

    /// <summary>What happens between two countries: a fixed time (half the round trip), and if asked for, stretches in which all is
    /// lost (the study's 9.2: 60 ms on average).</summary>
    public sealed class Between
    {
        readonly Random dice;
        readonly double half, share;
        double from, to;

        public Between(double roundTripMs, double lostShare, int seed)
        {
            half = roundTripMs / 2;
            share = lostShare;
            dice = new Random(seed);
            from = to = 0;
        }

        /// <summary>The time it takes a packet that goes in at <paramref name="ms"/>; negative when it is lost.</summary>
        public double Takes(double ms)
        {
            if (share <= 0) return half;
            while (ms >= to)
            {
                from = to - 60 * (1 - share) / share * Math.Log(1 - dice.NextDouble());
                to = from - 60 * Math.Log(1 - dice.NextDouble());
            }
            return ms >= from ? -1 : half;
        }
    }
}
