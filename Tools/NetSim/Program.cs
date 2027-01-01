using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using ChessFight.Network;

namespace ChessFight.NetSim
{
    /// <summary>
    /// NetSim LIST [seeds=100] [from=0] [out=FILE.csv]    every line of the list, before and after, as a table; exit code 2 when
    ///                                                    one of them came out worse (the study's 8.9, gate 2)
    /// NetSim legs | motion                               the lines and the pawns' ways against what they are set by
    /// </summary>
    public static class Program
    {
        static readonly CultureInfo Plain = CultureInfo.InvariantCulture;

        public static int Main(string[] args)
        {
            CultureInfo.DefaultThreadCurrentCulture = CultureInfo.CurrentCulture = Plain;
            Console.OutputEncoding = new UTF8Encoding(false);
            if (args.Length == 0) { Console.WriteLine("NetSim LIST [seeds=100] [from=0] [out=FILE.csv] | legs | motion"); return 1; }
            if (args[0] == "legs") { Legs(); return 0; }
            if (args[0] == "motion") { Ways(); return 0; }
            int seeds = 100, from = 0; string file = null;
            foreach (string a in args.Skip(1))
            {
                string[] kv = a.Split('=');
                if (kv[0] == "seeds") seeds = int.Parse(kv[1], Plain); else if (kv[0] == "from") from = int.Parse(kv[1], Plain); else if (kv[0] == "out") file = kv[1]; else throw new ArgumentException(a);
            }
            var list = File.ReadAllLines(args[0]).Select(l => l.Split('#')[0].Trim()).Where(l => l != "").Select(Parse).ToList();
            var csv = new List<string> { "name,seed,way,minutes,stops20,stops50,stops100,jumps,age,delay,over10ms,over33ms,ms,mends5,mends10,mends25,kicks,pawnminutes,selfstops" };
            Console.WriteLine("| 판 | 50 ms 멈칫/분 | 차이 | 20 ms 멈칫/분 | 순간이동/분 | 재생 지연 | 그림의 나이 | 10 ms / 33 ms 넘게 이은 시간 | 고침 10 / 25 cm (말 하나, 분당) | 덜컥임 (말 하나, 분당) | 스스로 끔 |");
            Console.WriteLine("|---|---|---|---|---|---|---|---|---|---|---|");
            var worse = new List<string>();
            foreach (var s in list)
            {
                var runs = new Seen[seeds][];
                // Seeds none of the study's (its new sample's, 100 further on).
                Parallel.For(0, seeds, new ParallelOptions { MaxDegreeOfParallelism = Environment.ProcessorCount }, i => runs[i] = Match.Run(s, (from + i + 101) * 7919 + 5000011));
                Console.WriteLine(Row(s, runs));
                if (Less(runs, x => x.Stops50 / x.Minutes, out _) > 1e-9) worse.Add($"{s.Name}: 50 ms 멈칫이 늘어남");
                if (Less(runs, x => x.Jumps / x.Minutes, out double jumps) > jumps) worse.Add($"{s.Name}: 순간이동이 95 % 구간 밖으로 늘어남");
                for (int i = 0; i < seeds; i++) for (int k = 0; k < 2; k++) csv.Add(Line(s, from + i, k, runs[i][k]));
            }
            if (file != null) File.WriteAllLines(file, csv);
            Console.WriteLine();
            Console.WriteLine($"판 {list.Count}가지, 저마다 {seeds}판. 멈칫이나 순간이동이 늘어난 것: " + (worse.Count == 0 ? "없음" : string.Join(" / ", worse)));
            return worse.Count == 0 ? 0 : 2;
        }

        static Scenario Parse(string line)
        {
            string[] words = line.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
            var s = new Scenario { Name = words[0].Replace('_', ' ') };
            foreach (string w in words.Skip(1))
            {
                string[] kv = w.Split('='); string v = kv[1];
                switch (kv[0])
                {
                    case "players": s.Players = int.Parse(v, Plain); break;
                    case "bots": s.Bots = int.Parse(v, Plain); break;
                    case "fake": s.Fake = new FakeLineProfile { RoundTripMs = int.Parse(v.Split('/')[0], Plain), Grade = int.Parse(v.Split('/')[1], Plain) }; break;
                    case "host": s.HostGrade = int.Parse(v, Plain); break;
                    case "lines": s.Grades = v.Split(',').Select(g => int.Parse(g, Plain)).ToArray(); break;
                    case "all": s.HostGrade = int.Parse(v, Plain); s.Grades = new[] { s.HostGrade }; break;
                    case "trip": s.RoundTripMs = double.Parse(v, Plain); break;
                    case "rate": s.Rate = int.Parse(v, Plain); break;
                    case "hostfps": s.HostFps = double.Parse(v, Plain); break;
                    case "fps": s.Fps = double.Parse(v, Plain); break;
                    case "long": s.LongShare = double.Parse(v.Split('/')[0], Plain); s.LongMs = double.Parse(v.Split('/')[1], Plain); break;
                    case "lostbetween": s.LostBetween = double.Parse(v, Plain); break;
                    case "seconds": s.Seconds = double.Parse(v, Plain); break;
                    case "stage": s.Stage = int.Parse(v, Plain); break;
                    default: throw new ArgumentException(w);
                }
            }
            return s;
        }

        // After less before, run by run: the mean, and half of its 95 % interval.
        static double Less(Seen[][] runs, Func<Seen, double> f, out double half)
        {
            var d = runs.Select(r => f(r[1]) - f(r[0])).ToArray(); double mean = d.Average();
            half = 1.96 * Math.Sqrt(d.Sum(v => (v - mean) * (v - mean)) / Math.Max(1, d.Length - 1) / d.Length);
            return mean;
        }

        static string Row(Scenario s, Seen[][] runs)
        {
            Func<Func<Seen, double>, int, double> mean = (f, k) => runs.Average(r => f(r[k]));
            double d = Less(runs, x => x.Stops50 / x.Minutes, out double half);
            var all = new Seen(); foreach (var r in runs) all.Add(r[1]);
            var c = all.RunOn;
            return string.Format(Plain, "| {0} | {1:0.00} → {2:0.00} | {3:+0.00;−0.00} ± {4:0.00} | {5:0.00} → {6:0.00} | {7:0.000} → {8:0.000} | {18:0} → {19:0} | {9:0} → {10:0} | {11:0.00} / {12:0.000} % | {13:0.000} / {14:0.000} | {15:0.0} → {16:0.0} | {17} |",
                s.Name, mean(x => x.Stops50 / x.Minutes, 0), mean(x => x.Stops50 / x.Minutes, 1), d, half,
                mean(x => x.Stops20 / x.Minutes, 0), mean(x => x.Stops20 / x.Minutes, 1), mean(x => x.Jumps / x.Minutes, 0), mean(x => x.Jumps / x.Minutes, 1), mean(x => x.Age, 0), mean(x => x.Age, 1),
                100 * c.Over10Ms / c.Ms, 100 * c.Over33Ms / c.Ms, c.PerPawnMinute(c.Mends10), c.PerPawnMinute(c.Mends25), mean(x => x.Kicks / x.PawnMinutes, 0), mean(x => x.Kicks / x.PawnMinutes, 1), c.Stops, mean(x => x.Delay, 0), mean(x => x.Delay, 1));
        }

        static string Line(Scenario s, int seed, int k, Seen x) => string.Format(Plain, "{0},{1},{2},{3:0.###},{4},{5},{6},{7},{8:0.0},{9:0.0},{10:0},{11:0},{12:0},{13},{14},{15},{16},{17:0.##},{18}",
            s.Name, seed, k == 0 ? "before" : "stage" + s.Stage, x.Minutes, x.Stops20, x.Stops50, x.Stops100, x.Jumps, x.Age, x.Delay, x.RunOn.Over10Ms, x.RunOn.Over33Ms, x.RunOn.Ms, x.RunOn.Mends5, x.RunOn.Mends10, x.RunOn.Mends25, x.Kicks, x.PawnMinutes, x.RunOn.Stops);

        // A leg's lateness over its quickest and its loss, against the study's table (5.3).
        static void Legs()
        {
            string[] study = { "", "2.5 / 0.01", "8.6 / 0.04", "33 / 0.2", "102 / 1", "370 / 5" };
            Console.WriteLine("| 등급 | p50 | p95 | p99 | p99.9 | 손실 % | 연구의 p99 / 손실 |"); Console.WriteLine("|---|---|---|---|---|---|---|");
            for (int g = 1; g <= 5; g++)
            {
                var late = new List<double>(); int lost = 0, n = 0;
                for (int seed = 1; seed <= 60; seed++) { var leg = new Leg(g, seed * 977); for (double t = 0; t < 1200000; t += 1000 / 60.0) { n++; double l = leg.Late(t); if (l < 0) lost++; else late.Add(l); } }
                late.Sort();
                Console.WriteLine(string.Format(Plain, "| g{0} | {1:0.0} | {2:0.0} | {3:0.0} | {4:0} | {5:0.000} | {6} |", g, At(late, .5), At(late, .95), At(late, .99), At(late, .999), 100.0 * lost / n, study[g]));
            }
        }

        // How far a pawn turns out to be from where the last 50 ms would have it (sideways alone), against the study's people (7.2).
        static void Ways()
        {
            string[] study = { "0.3 / 1.1 / 2.8 · 0.5 / 0.2 / 0.07", "0.7 / 2.5 / 5.8 · 1.3 / 0.5 / 0.25", "2.2 / 7.8 / 16 · 16 / 2.6 / 0.6", "3.6 / 15 / 31 · 38 / 13 / 1.4" };
            double[] ahead = { 10, 20, 50, 80 };
            Console.WriteLine("| 이어 그린 길이 | 가로 어긋남 p50 / p95 / p99 cm · 5 / 10 / 25 cm 넘는 % | 연구 (사람의 기록) |"); Console.WriteLine("|---|---|---|");
            for (int a = 0; a < ahead.Length; a++)
            {
                var off = new List<double>();
                for (int seed = 1; seed <= 40; seed++)
                {
                    var m = new Motion(300000, seed * 131);
                    for (double t = 1000; t < 299000; t += 37)
                    {
                        m.At(t - 50, out double x0, out _, out double z0); m.At(t, out double x1, out _, out double z1); m.At(t + ahead[a], out double x2, out _, out double z2);
                        if (m.Put(t + ahead[a])) continue;
                        double k = ahead[a] / 50; off.Add(100 * Math.Sqrt(Math.Pow(x1 + (x1 - x0) * k - x2, 2) + Math.Pow(z1 + (z1 - z0) * k - z2, 2)));
                    }
                }
                off.Sort(); Func<double, double> over = cm => 100.0 * off.Count(v => v > cm) / off.Count;
                Console.WriteLine(string.Format(Plain, "| {0:0} ms | {1:0.0} / {2:0.0} / {3:0.0} · {4:0.0} / {5:0.0} / {6:0.00} | {7} |", ahead[a], At(off, .5), At(off, .95), At(off, .99), over(5), over(10), over(25), study[a]));
            }
        }

        static double At(List<double> sorted, double share) => sorted[Math.Min(sorted.Count - 1, (int)(sorted.Count * share))];
    }
}
