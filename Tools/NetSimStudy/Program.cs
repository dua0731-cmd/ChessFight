// Research tool, never in a build (README.md, R1198). NetSim.dll run <scenarios.txt> <seeds> <out.csv> [lines.txt] [threads-part k/n]
// One line of the scenarios is one match setting (key=value ...); every seed is one independent match; one row per client.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using ChessFight.Network;

static class Program
{
    static string F(double v, string f = "0.##") => double.IsNaN(v) || double.IsInfinity(v) ? "" : v.ToString(f, CultureInfo.InvariantCulture);
    public const string Head = "name,seed,client,rtt,line,people,seen50,seen95,seen99,seenMean,key50,key95,key99,answ50,answ95,answ99,age50,age95,age99,delayMean,delay95,trip,wait,picture50,picture95,short50,short95,stops20,stops50,stops100,stops250,stoppedPct,stop95,jumps,fastPct,slowPct,lossPct,silences,silentPct,probes,seenShare,hostSeen,upKb,upPeakKb,pkts,share60,trips,trialFails,trialVoids,queueMax,dropPct,ptAnswered,ptSeen,hostSnaps,lead50,lead95,lead99,newest50,newest95,reachPct,reach10,reach20,reach33,reach50,reach95,reach99";

    static void Rows(OneMatch m, StringBuilder o)
    {
        var c = m.Config; double minutes = (c.Seconds - c.Warm) / 60; int i = 0;
        foreach (var s in m.Stats)
        {
            double pct(double ms) => s.DrawnMs > 0 ? 100 * ms / s.DrawnMs : 0;
            o.Append(string.Join(",", c.Name, c.Seed, i, F(c.At(c.Rtt, i)), c.At(c.Lines, i), c.People, F(s.Seen.Q(.5)), F(s.Seen.Q(.95)), F(s.Seen.Q(.99)), F(s.Seen.Mean), F(s.SeenKey.Q(.5)), F(s.SeenKey.Q(.95)), F(s.SeenKey.Q(.99)),
                F(s.Answered.Q(.5)), F(s.Answered.Q(.95)), F(s.Answered.Q(.99)), F(s.Age.Q(.5)), F(s.Age.Q(.95)), F(s.Age.Q(.99)), F(s.Delay.Mean), F(s.Delay.Q(.95)), F(s.Trip.Mean), F(s.Wait.Mean), F(s.PictureAge.Q(.5)), F(s.PictureAge.Q(.95)), F(s.Short.Q(.5)), F(s.Short.Q(.95)),
                F(s.Stops20 / minutes), F(s.Stops50 / minutes), F(s.Stops100 / minutes), F(s.Stops250 / minutes), F(pct(s.StoppedMs), "0.###"), F(s.Stop.Q(.95)), F(s.Jumps / minutes), F(pct(s.FastMs)), F(pct(s.SlowMs)), F(100 * s.LostShare / Math.Max(1, s.LostShareN)), F(s.Silences / minutes), F(100 * s.SilentMs / 1000 / (c.Seconds - c.Warm), "0.###"),
                s.Probes, F(s.Probes > 0 ? 100.0 * s.ProbesSeen / s.Probes : 0), F(m.HostSeen.Mean), F(m.UploadKb), F(m.UploadPeakKb), F(m.PacketsPerSecond), F(100 * m.FastShare), m.Trips, m.TrialFails, m.TrialVoids, F(m.QueueMax), F(100 * m.Dropped), F(s.PtAnswered.Mean), F(s.PtSeen.Mean), F(m.SnapsPerSecond), F(s.Lead.Q(.5)), F(s.Lead.Q(.95)), F(s.Lead.Q(.99)), F(s.NewestAge.Q(.5)), F(s.NewestAge.Q(.95)), F(100 * s.Reached.Over(0.5), "0.###"), F(100 * s.Reached.Over(10), "0.###"), F(100 * s.Reached.Over(20), "0.###"), F(100 * s.Reached.Over(33), "0.###"), F(100 * s.Reached.Over(50), "0.###"), F(s.Reached.Q(.95)), F(s.Reached.Q(.99)))).Append('\n');
            i++;
        }
    }

    /// <summary>The copy with its numbers left open answers as the game's own class with the game's numbers.</summary>
    static void CheckTuned()
    {
        var rng = new Rng(3); var a = new GameDelay(); var b = new TunedDelay(2.5, 160, 2); double local = 5000; uint host = 0; double worst = 0;
        for (int i = 0; i < 200000; i++)
        {
            double iv = (i / 9000) % 2 == 0 ? 1000.0 / 60 : 1000.0 / 30; int lost = rng.U() < .03 ? 1 + (int)rng.Exp(1) : 0; host += (uint)Math.Round(iv * (1 + lost)); local += iv * (1 + lost); double late = local + rng.Gamma(6, 1) + (rng.U() < .003 ? rng.Exp(120) : 0);
            a.Arrived(late, host, lost, late, i % 40000 > 10000); b.Arrived(late, host, lost, late, i % 40000 > 10000); worst = Math.Max(worst, Math.Abs(a.Milliseconds - b.Milliseconds));
        }
        Console.WriteLine("open copy of PlaybackDelay against the game's own class over 200000 snapshots: largest difference " + worst.ToString("0.000000", CultureInfo.InvariantCulture) + " ms");
    }

    /// <summary>One leg on its own for two hours at 60 packets a second: the spread and tail of each line in lines.txt.</summary>
    static void CheckLines(Dictionary<string, LineSpec> lines, string[] names)
    {
        Console.WriteLine("line  sd  p50  p90  p95  p99  p99.9  over50/10k  over100/10k  over200/10k  loss%");
        foreach (var name in names)
        {
            var h = new Hist(0, 4000, 0.1); long lost = 0, sent = 0;
            for (int seed = 1; seed <= 8; seed++) { var rng = new Rng((ulong)seed * 31); double horizon = 7200000 / 4; var a = new Access(lines[name], horizon + 5000, rng); double last = 0; for (double t = 0; t < horizon; t += 1000.0 / 60) { sent++; if (a.Loses(t, 0, rng)) lost++; last = Math.Max(last, a.Through(t, 0, rng)); h.Add(last - t); } }
            Console.WriteLine(string.Join("  ", name, F(Math.Sqrt(h.SumSq / h.N - h.Mean * h.Mean)), F(h.Q(.5)), F(h.Q(.9)), F(h.Q(.95)), F(h.Q(.99)), F(h.Q(.999)), F(1e4 * h.Over(50)), F(1e4 * h.Over(100)), F(1e4 * h.Over(200)), F(100.0 * lost / sent, "0.####")));
        }
    }

    static int Main(string[] args)
    {
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture; CultureInfo.CurrentCulture = CultureInfo.InvariantCulture; Console.OutputEncoding = Encoding.UTF8;
        if (args[0] == "check") { CheckTuned(); return 0; } if (args[0] == "elect") { Elect.Run(args[1], int.Parse(args[2]), args[3], args.Length > 4 ? double.Parse(args[4]) : .35); return 0; }
        if (args[0] == "lines") { CheckLines(LineSpec.Load(args[1]), args.Skip(2).ToArray()); return 0; }
        var lines = LineSpec.Load(args.Length > 4 ? args[4] : "lines.txt"); int seeds = int.Parse(args[2]), part = 0, parts = 1;
        if (args.Length > 5) { var p = args[5].Split('/'); part = int.Parse(p[0]); parts = int.Parse(p[1]); }
        var frames = new StringBuilder(); var extra = new StringBuilder(); var reachOut = new StringBuilder(); var pairs = new StringBuilder(); var traces = new StringBuilder(); var o = new StringBuilder(); if (part == 0) o.Append(Head).Append('\n'); int job = 0; var watch = System.Diagnostics.Stopwatch.StartNew(); int runs = 0;
        foreach (var raw in File.ReadAllLines(args[1]))
        {
            string line = raw.Split('#')[0].Trim(); if (line.Length == 0) continue;
            for (int s = 1; s <= seeds; s++, job++) { if (job % parts != part) continue; var c = Cfg.Parse(line); c.Seed = (ulong)s * 7919 + c.Seed; var m = new OneMatch(c, lines); m.Run(); Rows(m, o); if (c.Trace) traces.Append(m.TraceOut); if (c.FrameDump) frames.Append(m.FrameOut); { int backs = 0, sw = 0; double most = 0, quick = 0, drawn = 0, sum = 0, fast = 0, slow = 0, stood = 0; int n = 0; foreach (var st in m.Stats) { backs += st.Backs; sw += st.Switches; most = Math.Max(most, st.BackMost); quick += st.QuickMs; drawn += st.DrawnMs; sum += st.BackSum; fast += st.FastMs; slow += st.SlowMs; stood += st.StoppedMs; n++; } extra.Append(string.Join(",", c.Name, c.Seed, F(n * (c.Seconds - c.Warm) / 60), backs, F(most), F(sum), sw, F(100 * quick / drawn), F(100 * fast / drawn, "0.###"), F(100 * slow / drawn, "0.###"), F(100 * stood / drawn, "0.###"))).Append('\n'); } if (c.ReachFile) { double mins = 0; long[] a = new long[121], b = new long[121]; foreach (var st in m.Stats) { mins += (c.Seconds - c.Warm) / 60; for (int q = 0; q < st.Reached.Bins.Length; q++) { a[Math.Min(120, q)] += st.Reached.Bins[q]; b[Math.Min(120, q)] += st.RunOn.Bins[q]; } } reachOut.Append(c.Name).Append(',').Append(c.Seed).Append(',').Append(F(mins)).Append(',').Append(string.Join(" ", a)).Append(',').Append(string.Join(" ", b)).Append('\n'); } if (c.Pairs) foreach (var st in m.Stats) foreach (var (age, lag) in st.Pairs) pairs.Append(c.Name).Append(',').Append(F(age, "0.#")).Append(',').Append(F(lag, "0.#")).Append('\n'); runs++; }
        }
        File.WriteAllText(args[3], o.ToString()); File.WriteAllText(args[3] + ".extra", extra.ToString()); if (frames.Length > 0) File.WriteAllText(args[3] + ".frames", frames.ToString()); if (reachOut.Length > 0) File.WriteAllText(args[3] + ".reach", reachOut.ToString()); if (traces.Length > 0) File.WriteAllText(args[3] + ".trace", traces.ToString()); if (pairs.Length > 0) File.WriteAllText(args[3] + ".pairs", pairs.ToString()); Console.WriteLine($"{runs} matches in {watch.Elapsed.TotalSeconds:0.0} s"); return 0;
    }
}
