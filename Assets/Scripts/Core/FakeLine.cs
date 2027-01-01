using System;
using System.Collections.Generic;
using System.Globalization;

namespace ChessFight.Network
{
    /// <summary>
    /// R1225 (GLOBAL_LATENCY_STUDY 8.8): a line to somebody far away, laid over this PC's real one: the round trip the two
    /// countries add and the home line it ends in, by the study's grades (2.5, 5.3): 1 a wire, 2 a quiet Wi-Fi, 3 one with
    /// neighbours, 4 a crowded one.
    /// </summary>
    public struct FakeLineProfile
    {
        /// <summary>A development build's start with it on: "-fakeLine=130" or "-fakeLine=130,g3".</summary>
        public const string Argument = "-fakeLine";
        public const int MostRoundTripMs = 300, DefaultGrade = 2, Grades = 4;
        /// <summary>The steps of the key, ms: none, then between two North American coasts (67), Western Europe and the east of
        /// North America (105), Pawn Rush's limit (130), Western Europe and the west of North America, where it goes after 90 s
        /// (150), the limit once stage 3 is in (175), the far rooms (200).</summary>
        public static readonly int[] RoundTrips = { 0, 67, 105, 130, 150, 175, 200 };

        public int RoundTripMs, Grade;
        public bool Active => RoundTripMs > 0;

        /// <summary>How late a packet is once in a hundred on the home part of the way (ms), and the share lost there.</summary>
        public double LateMs => Grade <= 1 ? 2.5 : Grade == 2 ? 8.6 : Grade == 3 ? 33 : 102;
        public double Loss => Grade <= 1 ? 0.0001 : Grade == 2 ? 0.0004 : Grade == 3 ? 0.002 : 0.01;

        public override string ToString() => !Active ? "" : "왕복 +" + RoundTripMs + " ms, "
            + (Grade <= 1 ? "유선" : Grade == 2 ? "조용한 와이파이" : Grade == 3 ? "이웃 있는 와이파이" : "붐비는 와이파이") + "(g" + Math.Max(1, Math.Min(Grades, Grade)) + ")";

        /// <summary>The key's next distance, the same home line.</summary>
        public FakeLineProfile Farther()
        {
            int next = 0;
            foreach (int ms in RoundTrips) if (ms > RoundTripMs) { next = ms; break; }
            return new FakeLineProfile { RoundTripMs = next, Grade = Grade };
        }

        /// <summary>The next home line, the same distance.</summary>
        public FakeLineProfile Worse() => new FakeLineProfile { RoundTripMs = RoundTripMs, Grade = Grade % Grades + 1 };

        /// <summary>The command line's ask; off when it is absent or makes no sense.</summary>
        public static FakeLineProfile Parse(string[] args)
        {
            var profile = new FakeLineProfile { Grade = DefaultGrade };
            if (args == null) return profile;
            foreach (string arg in args)
            {
                if (arg == null || !arg.StartsWith(Argument + "=", StringComparison.Ordinal)) continue;
                string[] parts = arg.Substring(Argument.Length + 1).Split(',');
                if (!int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out int ms)) continue;
                profile.RoundTripMs = Math.Min(MostRoundTripMs, ms);
                if (parts.Length > 1 && parts[1].Length == 2 && parts[1][0] == 'g' && parts[1][1] >= '1' && parts[1][1] <= '0' + Grades)
                    profile.Grade = parts[1][1] - '0';
            }
            return profile;
        }
    }

    /// <summary>
    /// R1225: one direction of a fake line: what goes in comes out half the round trip later, a little unevenly (packets close
    /// together are late together, so a held-up line lets them go in a bunch) and with some lost - single ones, and more in bad
    /// patches of a few seconds. Packets keep their order, as they nearly always do on a real line (the study's 5.3).
    /// A reliable message is never lost: Steam sends it again, so it comes a round trip later and holds back the reliable ones
    /// behind it alone. Times are seconds on any one clock.
    /// </summary>
    public sealed class FakeWay<T>
    {
        const double Together = 0.045;                      // how long lateness lasts (s)
        const double BadShare = 0.05, BadSeconds = 5, BadTimes = 12;   // bad patches: of the time, how long, how much more is lost
        const double ResendSeconds = 0.05;
        struct Entry { public double Due; public T Item; }
        readonly Queue<Entry> loose = new Queue<Entry>(), sure = new Queue<Entry>();
        readonly Random random;
        double lateness, at = double.NaN, looseDue = double.NegativeInfinity, sureDue = double.NegativeInfinity, patchEnds = double.NegativeInfinity;
        bool bad;
        public FakeLineProfile Profile;
        public int Count => loose.Count + sure.Count;

        public FakeWay(int seed = 0) { random = seed == 0 ? new Random() : new Random(seed); }

        /// <summary>Takes a packet in at <paramref name="now"/>; false when it is lost.</summary>
        public bool Push(T item, double now, bool reliable)
        {
            double due = now + Profile.RoundTripMs / 2000.0 + Late(now);
            if (Lost(now))
            {
                if (!reliable) return false;
                due += Profile.RoundTripMs / 1000.0 + ResendSeconds;
            }
            if (reliable) sure.Enqueue(new Entry { Due = sureDue = Math.Max(sureDue, due), Item = item });
            else loose.Enqueue(new Entry { Due = looseDue = Math.Max(looseDue, due), Item = item });
            return true;
        }

        /// <summary>The next packet due by <paramref name="until"/>, and when it was.</summary>
        public bool Take(double until, out T item, out double due)
        {
            var from = sure.Count > 0 && (loose.Count == 0 || sure.Peek().Due < loose.Peek().Due) ? sure : loose;
            if (from.Count == 0 || from.Peek().Due > until) { item = default; due = 0; return false; }
            var next = from.Dequeue();
            item = next.Item;
            due = next.Due;
            if (Count == 0) looseDue = sureDue = double.NegativeInfinity;
            return true;
        }

        public void Clear()
        {
            loose.Clear();
            sure.Clear();
            looseDue = sureDue = double.NegativeInfinity;
        }

        // A wandering number (its spread that of a bell curve), squared: mostly near nothing, past LateMs once in a hundred.
        double Late(double now)
        {
            double keep = double.IsNaN(at) ? 0 : Math.Exp(-Math.Max(0, now - at) / Together);
            at = now;
            lateness = lateness * keep + Math.Sqrt(1 - keep * keep) * Bell();
            double share = lateness / 2.576;
            return Math.Min(3, share * share) * Profile.LateMs / 1000.0;
        }

        bool Lost(double now)
        {
            if (now >= patchEnds)
            {
                bad = !double.IsNegativeInfinity(patchEnds) && !bad;
                double mean = bad ? BadSeconds : BadSeconds * (1 - BadShare) / BadShare;
                patchEnds = now - mean * Math.Log(1 - random.NextDouble());
            }
            double loss = Profile.Loss * (bad ? BadTimes : (1 - BadShare * BadTimes) / (1 - BadShare));
            return random.NextDouble() < loss;
        }

        double Bell() => Math.Sqrt(-2 * Math.Log(1 - random.NextDouble())) * Math.Cos(2 * Math.PI * random.NextDouble());
    }
}
