// Research tool, never in a build (README.md, R1198): random numbers, histograms and the modelled lines between PCs.
// All times are true milliseconds (double). Nothing here decides anything the game decides: the game's own Core classes do.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

/// <summary>xoshiro256**, seeded by splitmix64: the same runs on every machine.</summary>
sealed class Rng
{
    ulong a, b, c, d;
    public Rng(ulong seed)
    {
        ulong z = seed * 0x9E3779B97F4A7C15UL + 0x1234567;
        a = Mix(ref z); b = Mix(ref z); c = Mix(ref z); d = Mix(ref z);
    }
    static ulong Mix(ref ulong s) { s += 0x9E3779B97F4A7C15UL; ulong z = s; z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL; z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL; return z ^ (z >> 31); }
    static ulong Rot(ulong x, int k) => (x << k) | (x >> (64 - k));
    public ulong Bits() { ulong r = Rot(b * 5, 7) * 9, t = b << 17; c ^= a; d ^= b; b ^= c; a ^= d; c ^= t; d = Rot(d, 45); return r; }
    public double U() => (Bits() >> 11) * (1.0 / (1UL << 53));
    public double Range(double lo, double hi) => lo + (hi - lo) * U();
    public double Exp(double mean) => mean <= 0 ? 0 : -Math.Log(1 - U()) * mean;
    public double Normal() { double u = Math.Max(1e-300, U()), v = U(); return Math.Sqrt(-2 * Math.Log(u)) * Math.Cos(2 * Math.PI * v); }
    /// <summary>Gamma with this mean and shape (shape 1: exponential).</summary>
    public double Gamma(double mean, double shape)
    {
        if (mean <= 0) return 0;
        if (shape == 1) return Exp(mean);
        double k = shape, boost = 1;
        if (k < 1) { boost = Math.Pow(Math.Max(1e-300, U()), 1 / k); k += 1; }
        double q = k - 1.0 / 3, s = 1 / Math.Sqrt(9 * q);
        for (;;)
        {
            double x = Normal(), v = 1 + s * x; if (v <= 0) continue; v = v * v * v;
            if (Math.Log(Math.Max(1e-300, U())) < 0.5 * x * x + q - q * v + q * Math.Log(v)) return q * v * boost * mean / shape;
        }
    }
    public double LogNormal(double median, double sigma) => median * Math.Exp(sigma * Normal());
}

/// <summary>Values counted in fixed bins; quantiles by straight line inside a bin.</summary>
sealed class Hist
{
    readonly double lo, step; readonly int[] bins; public long N; public double Sum, SumSq, Max = double.MinValue, Min = double.MaxValue;
    public Hist(double lo, double hi, double step) { this.lo = lo; this.step = step; bins = new int[(int)Math.Ceiling((hi - lo) / step) + 1]; }
    public void Add(double v)
    {
        if (double.IsNaN(v)) return;
        N++; Sum += v; SumSq += v * v; if (v > Max) Max = v; if (v < Min) Min = v;
        int i = (int)Math.Floor((v - lo) / step); bins[i < 0 ? 0 : i >= bins.Length ? bins.Length - 1 : i]++;
    }
    public double Mean => N == 0 ? double.NaN : Sum / N; public int[] Bins => bins;
    public double Q(double q)
    {
        if (N == 0) return double.NaN;
        double want = q * N; long at = 0;
        for (int i = 0; i < bins.Length; i++)
        {
            if (at + bins[i] >= want && bins[i] > 0) { double v = lo + step * (i + (want - at) / bins[i]); return Math.Max(Min, Math.Min(Max, v)); }
            at += bins[i];
        }
        return Max;
    }
    /// <summary>The share of values over <paramref name="v"/>.</summary>
    public double Over(double v)
    {
        if (N == 0) return double.NaN;
        long n = 0; int from = (int)Math.Floor((v - lo) / step);
        for (int i = Math.Max(0, from); i < bins.Length; i++) n += bins[i];
        return (double)n / N;
    }
}

/// <summary>How a home's line behaves on top of a fixed trip time. One way, ms; read from lines.txt.</summary>
sealed class LineSpec
{
    public string Name = "none";
    /// <summary>Every packet's own extra wait (gamma).</summary>
    public double Fast, FastShape = 1;
    /// <summary>A slow swell: standard deviation and how long it takes to change (s).</summary>
    public double Swell, SwellSeconds = 20;
    /// <summary>The line stands still for a moment and lets everything go together (a wireless link): how often, the median length, its
    /// spread (sigma of the log) and the longest.</summary>
    public double StopsPerMinute, StopMs, StopSigma = 0.6, StopMostMs = 3000;
    /// <summary>Single packets lost, and bad patches: how often, their mean length and the share lost inside one.</summary>
    public double Loss, PatchesPerMinute, PatchMs, PatchLoss = 0.8;
    /// <summary>The study's own line model (GLOBAL_LATENCY_STUDY.md 5.3): a log-normal fast part whose normal score is an AR(1) walk (tau, ms), stops
    /// with Pareto lengths, runs of lost packets (the chance per packet at 60 a second that one starts) and rare outages.</summary>
    public double Median, Sigma, TauMs = 30, StopMin, StopAlpha = 2.4, Burst, OutsPerMinute, OutMinMs = 3000, OutAlpha = 1.05, OutMostMs = 120000;
    /// <summary>A measured first hop played back (round trips, ms, 60 a second; -1 lost): half of it each way.</summary>
    public double[] Trace;

    public static Dictionary<string, LineSpec> Load(string file)
    {
        var all = new Dictionary<string, LineSpec> { { "none", new LineSpec() } };
        if (!File.Exists(file)) return all;
        foreach (var raw in File.ReadAllLines(file))
        {
            string line = raw.Split('#')[0].Trim(); if (line.Length == 0) continue;
            var parts = line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            var s = new LineSpec { Name = parts[0] };
            for (int i = 1; i < parts.Length; i++)
            {
                var kv = parts[i].Split('='); double v = double.Parse(kv[1], CultureInfo.InvariantCulture);
                switch (kv[0])
                {
                    case "fast": s.Fast = v; break;
                    case "shape": s.FastShape = v; break;
                    case "swell": s.Swell = v; break;
                    case "swellS": s.SwellSeconds = v; break;
                    case "stops": s.StopsPerMinute = v; break;
                    case "stopMs": s.StopMs = v; break;
                    case "stopSigma": s.StopSigma = v; break;
                    case "stopMost": s.StopMostMs = v; break;
                    case "median": s.Median = v; break; case "sigma": s.Sigma = v; break; case "tau": s.TauMs = v; break; case "stopMin": s.StopMin = v; break; case "stopAlpha": s.StopAlpha = v; break;
                    case "burst": s.Burst = v; break; case "outs": s.OutsPerMinute = v; break; case "outMin": s.OutMinMs = v; break; case "outMost": s.OutMostMs = v; break;
                    case "loss": s.Loss = v; break;
                    case "patches": s.PatchesPerMinute = v; break;
                    case "patchMs": s.PatchMs = v; break;
                    case "patchLoss": s.PatchLoss = v; break; case "trace": s.Trace = File.ReadAllLines(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(file)), "trace" + kv[1] + ".txt")).Where(x => x.Length > 0).Select(x => double.Parse(x, CultureInfo.InvariantCulture)).ToArray(); break;
                    default: throw new Exception("unknown key " + kv[0] + " in " + file);
                }
            }
            all[s.Name] = s;
        }
        return all;
    }
}

/// <summary>One home's line over a whole run: when it stands still, its bad patches, its slow swell. Both directions share the stops
/// and the patches (they are the radio's), each packet draws its own fast part.</summary>
sealed class Access
{
    public readonly LineSpec Spec;
    readonly List<double> stopFrom = new List<double>(), stopTo = new List<double>(), patchFrom = new List<double>(), patchTo = new List<double>();
    readonly float[] swell; const double Grid = 100, Fine = 5; readonly double traceFrom; readonly float[][] score = new float[2][]; readonly List<double>[] runFrom = { new List<double>(), new List<double>() }, runTo = { new List<double>(), new List<double>() };
    // How many packets in a row are lost, once one is (Tambur, NSDI 2023, the shares the study took from it).
    static readonly double[] RunShare = { 0.619, 0.19, 0.064, 0.028, 0.05, 0.049 }; static readonly int[] RunLow = { 1, 2, 3, 4, 5, 10 }, RunHigh = { 1, 2, 3, 4, 9, 30 };
    static int Run(Rng rng) { double u = rng.U(), at = 0; for (int i = 0; i < RunShare.Length; i++) { at += RunShare[i]; if (u < at || i == RunShare.Length - 1) return RunLow[i] + (int)(rng.U() * (RunHigh[i] - RunLow[i] + 1)); } return 1; }
    static double Pareto(Rng rng, double min, double alpha, double most) => Math.Min(most, min * Math.Pow(Math.Max(1e-12, 1 - rng.U()), -1 / alpha));
    /// <summary>A stop put in by hand (the host's line standing still at a known moment).</summary>
    public void Stop(double at, double ms, bool loses) { if (loses) { for (int d = 0; d < 2; d++) { int k = Last(runFrom[d], at) + 1; runFrom[d].Insert(k, at); runTo[d].Insert(k, at + ms); } } else { int k = Last(stopFrom, at) + 1; stopFrom.Insert(k, at); stopTo.Insert(k, at + ms); } }
    public Access(LineSpec spec, double horizonMs, Rng rng)
    {
        Spec = spec; traceFrom = spec.Trace != null ? rng.Range(0, spec.Trace.Length) : 0;
        if (spec.StopsPerMinute > 0) for (double t = rng.Exp(60000 / spec.StopsPerMinute); t < horizonMs;) { double len = spec.StopMin > 0 ? Pareto(rng, spec.StopMin, spec.StopAlpha, spec.StopMostMs) : Math.Min(spec.StopMostMs, rng.LogNormal(spec.StopMs, spec.StopSigma)); stopFrom.Add(t); stopTo.Add(t + len); t += len + rng.Exp(60000 / spec.StopsPerMinute); }
        if (spec.PatchesPerMinute > 0) for (double t = rng.Exp(60000 / spec.PatchesPerMinute); t < horizonMs;) { double len = rng.Exp(spec.PatchMs); patchFrom.Add(t); patchTo.Add(t + len); t += len + rng.Exp(60000 / spec.PatchesPerMinute); }
        for (int d = 0; d < 2; d++)
        {
            if (spec.Median > 0) { var z = score[d] = new float[(int)(horizonMs / Fine) + 3]; double keep = Math.Exp(-Fine / spec.TauMs), kick = Math.Sqrt(1 - keep * keep), x = rng.Normal(); for (int i = 0; i < z.Length; i++) { z[i] = (float)x; x = x * keep + kick * rng.Normal(); } }
            if (spec.Burst > 0) for (double t = rng.Exp(1000 / (60 * spec.Burst)); t < horizonMs;) { double len = Run(rng) * 1000.0 / 60; runFrom[d].Add(t); runTo[d].Add(t + len); t += len + rng.Exp(1000 / (60 * spec.Burst)); }
        }
        if (spec.OutsPerMinute > 0) for (double t = rng.Exp(60000 / spec.OutsPerMinute); t < horizonMs;) { double len = Pareto(rng, spec.OutMinMs, spec.OutAlpha, spec.OutMostMs); Stop(t, len, true); t += len + rng.Exp(60000 / spec.OutsPerMinute); }
        if (spec.Swell > 0)
        {
            // An Ornstein-Uhlenbeck walk, never below nothing: a line gets slower than its best, not faster.
            swell = new float[(int)(horizonMs / Grid) + 3]; double keep = Math.Exp(-Grid / (spec.SwellSeconds * 1000)), kick = Math.Sqrt(1 - keep * keep), x = rng.Normal();
            for (int i = 0; i < swell.Length; i++) { swell[i] = (float)(Math.Abs(x) * spec.Swell); x = x * keep + kick * rng.Normal(); }
        }
    }
    static int Last(List<double> from, double t) { int lo = 0, hi = from.Count; while (lo < hi) { int m = (lo + hi) / 2; if (from[m] <= t) lo = m + 1; else hi = m; } return lo - 1; }
    /// <summary>When a packet that reaches the radio at t gets through it; dir 0 out of the home, 1 into it.</summary>
    public double Through(double t, int dir, Rng rng)
    {
        double asked = t;
        int i = stopFrom.Count > 0 ? Last(stopFrom, t) : -1;
        if (i >= 0 && t < stopTo[i]) t = stopTo[i];
        if (swell != null) { double g = t / Grid; int k = Math.Max(0, Math.Min(swell.Length - 2, (int)g)); double f = Math.Min(1, g - k); t += swell[k] + (swell[k + 1] - swell[k]) * f; }
        if (Spec.Trace != null) { double r = Spec.Trace[(int)(traceFrom + t * 0.06) % Spec.Trace.Length]; t += Math.Max(0, r) / 2; }
        if (score[dir] != null) t += Spec.Median * Math.Exp(Spec.Sigma * score[dir][Math.Max(0, Math.Min(score[dir].Length - 1, (int)(asked / Fine)))]);
        return t + rng.Gamma(Spec.Fast, Spec.FastShape);
    }
    public bool Loses(double t, int dir, Rng rng)
    {
        if (runFrom[dir].Count > 0) { int k = Last(runFrom[dir], t); if (k >= 0 && t < runTo[dir][k]) return true; }
        if (Spec.Loss > 0 && rng.U() < Spec.Loss) return true; if (Spec.Trace != null && Spec.Trace[(int)(traceFrom + t * 0.06) % Spec.Trace.Length] < 0) return true;
        if (patchFrom.Count == 0) return false;
        int i = Last(patchFrom, t); return i >= 0 && t < patchTo[i] && rng.U() < Spec.PatchLoss;
    }
    public bool Standing(double t) { int i = stopFrom.Count > 0 ? Last(stopFrom, t) : -1; return i >= 0 && t < stopTo[i]; }
}

/// <summary>The host's upload: one queue in its router. Speed in KB/s (0: no limit), how long it queues before it drops (ms).</summary>
sealed class Uplink
{
    readonly double cap, buffer; double freeAt; public double QueueMax; public long Dropped, Taken; public double Bytes;
    public Uplink(double kbPerSecond, double otherKb, double bufferMs) { cap = kbPerSecond <= 0 ? 0 : Math.Max(1, kbPerSecond - otherKb) * 1024 / 1000; buffer = bufferMs; }
    /// <summary>When the packet has left the router, or NaN when the queue had no room.</summary>
    public double Send(double t, double bytes)
    {
        Bytes += bytes; Taken++;
        if (cap <= 0) return t;
        if (freeAt < t) freeAt = t;
        if (freeAt - t + bytes / cap > buffer) { Dropped++; return double.NaN; }
        freeAt += bytes / cap; if (freeAt - t > QueueMax) QueueMax = freeAt - t;
        return freeAt;
    }
    public double Wait(double t) => cap <= 0 ? 0 : Math.Max(0, freeAt - t);
}
