// R1072 12-17 · the water splash's numbers, measured and searched outside Unity on the game's own model
// (Assets/Scripts/PawnRush/WaterSplashModel.cs). Each splash is built and every particle stepped with the model's own
// Step (gravity, Schiller-Naumann drag) at 1/120 s - what WS_Splash.compute does on the GPU - over many seeds.
//
// The targets (Tools/WaterSplash/README.md says why):
//   crown   the curtain's top (95th percentile of its flakes) at 0.22 x V^2 / 2g, straight down, no wind
//   cover   the curtain's flakes overlapping 1.45 times round its rim at its peak (a sheet, not dots)
//   jet     the Worthington jet's top at 0.30 x V^2 / 2g, never over 2.0 m (twice a pawn's height)
//   budget  at most 3000 particles for the hardest landing (14 m/s): 10 at once in the 32768 buffer
//   gone    99 % of the particles gone within 3.6 s (a splash's rings last 5 s)
// Prints the search, then every number and the table of what the model does from 2 to 14 m/s.
using System;
using System.Collections.Generic;
using System.Linq;
using ChessFight.PawnRush;
using UnityEngine;
using M = ChessFight.PawnRush.WaterSplashModel;

static class SplashCalibrate
{
    const int Seeds = 48;
    const float Dt = 1f / 120f, TwoG = 2f * M.Gravity;
    const float CrownTarget = .22f, CoverTarget = 1.45f, JetTarget = .30f, JetTop = 2f, Budget = 3000f, GoneBy = 3.6f;

    sealed class Measure
    {
        public float Crown, Cover, Jet, Count, Gone99, MistHang, SprayReach, DropMax;
    }

    static Measure Run(float v, int seeds = Seeds)
    {
        var crown = new List<float>(); var cover = new List<float>(); var jet = new List<float>();
        var count = new List<float>(); var gone = new List<float>(); var hang = new List<float>();
        var reach = new List<float>(); var dropMax = new List<float>();
        var list = new List<M.Particle>();
        for (int s = 0; s < seeds; s++)
        {
            list.Clear();
            M.Build(Vector3.zero, new Vector3(0f, -v, 0f), new System.Random(1000 + s), list, null);
            count.Add(list.Count);
            var ps = list.ToArray();
            float dropTop = 0f;
            var deaths = new List<float>();
            // the first sheet's flakes at their peak, for the cover
            float tPeak = M.CurtainSpeed * v * Mathf.Sin(M.CurtainAngle * Mathf.Deg2Rad) / M.Gravity + M.CurtainTime * .5f / M.CurtainSlices;
            bool covered = false;
            int firstSheet = Array.FindIndex(ps, p => p.Kind == M.Sheet);
            int perSlice = 0;
            if (firstSheet >= 0) { float a0 = ps[firstSheet].Age; while (firstSheet + perSlice < ps.Length && ps[firstSheet + perSlice].Kind == M.Sheet && ps[firstSheet + perSlice].Age == a0) perSlice++; }
            var top = new float[ps.Length];
            for (float t = 0f; t < 6f; t += Dt)
            {
                bool any = false;
                for (int i = 0; i < ps.Length; i++)
                {
                    bool born = ps[i].Age >= 0f;
                    bool alive = M.Step(ref ps[i], Dt);
                    if (!alive) { if (born && !float.IsNaN(top[i])) { deaths.Add(t); if (ps[i].Kind == M.Drop) reach.Add(new Vector2(ps[i].P.x, ps[i].P.z).magnitude); if (ps[i].Kind == M.Mist) hang.Add(ps[i].Age); top[i] = float.NaN; } continue; }
                    any = true;
                    if (ps[i].Age < 0f) continue;
                    top[i] = Mathf.Max(top[i], ps[i].P.y);
                }
                if (!covered && t >= tPeak && perSlice > 0)
                {
                    covered = true;
                    var angles = new List<float>(); float rr = 0f, size = 0f;
                    for (int i = firstSheet; i < firstSheet + perSlice; i++)
                    {
                        angles.Add(Mathf.Atan2(ps[i].P.z, ps[i].P.x));
                        rr += new Vector2(ps[i].P.x, ps[i].P.z).magnitude; size += 2f * ps[i].Shown;
                    }
                    rr /= perSlice; size /= perSlice;
                    cover.Add(size / (2f * Mathf.PI * rr / perSlice));
                }
                if (!any) break;
            }
            // the tops: every sheet flake and jet particle flown on its own
            crown.Add(Percentile(SheetTops(v, s), .95f));
            jet.Add(JetTopOf(v, s));
            deaths.Sort();
            gone.Add(deaths.Count > 0 ? deaths[(int)(deaths.Count * .99f)] : 0f);
            dropMax.Add(dropTop);
        }
        return new Measure
        {
            Crown = Median(crown), Cover = Median(cover), Jet = Median(jet), Count = count.Average(), Gone99 = Median(gone),
            MistHang = Median(hang), SprayReach = Percentile(reach, .9f),
        };
    }

    // Every particle of one kind flown on its own, its highest point kept.
    static List<float> Tops(List<M.Particle> built, int kind)
    {
        var tops = new List<float>();
        foreach (var p0 in built)
        {
            if ((int)p0.Kind != kind) continue;
            var p = p0; p.Age = 0f;
            float best = p.P.y;
            for (float t = 0f; t < 6f && M.Step(ref p, Dt); t += Dt) best = Mathf.Max(best, p.P.y);
            tops.Add(best);
        }
        return tops;
    }

    static List<float> SheetTops(float v, int s) => Tops(Rebuild(v, s), M.Sheet);
    static float JetTopOf(float v, int s) { var t = Tops(Rebuild(v, s), M.Jet); return t.Count > 0 ? t.Max() : 0f; }

    static List<M.Particle> Rebuild(float v, int s)
    {
        var l = new List<M.Particle>();
        M.Build(Vector3.zero, new Vector3(0f, -v, 0f), new System.Random(1000 + s), l, null);
        return l;
    }

    static float Median(List<float> x) => Percentile(x, .5f);
    static float Percentile(List<float> x, float q)
    {
        if (x.Count == 0) return 0f;
        var s = x.OrderBy(a => a).ToList();
        return s[Mathf.Clamp((int)(q * (s.Count - 1) + .5f), 0, s.Count - 1)];
    }

    // Bisection on one number until f(number) meets the target (f rising with the number).
    static float Solve(string name, Action<float> set, Func<float> f, float target, float lo, float hi)
    {
        for (int i = 0; i < 18; i++)
        {
            float mid = .5f * (lo + hi);
            set(mid);
            float got = f();
            if (got < target) lo = mid; else hi = mid;
        }
        float x = .5f * (lo + hi);
        set(x);
        Console.WriteLine($"  {name,-16} = {x:0.0000}   ({f():0.000} for target {target:0.000})");
        return x;
    }

    static void Main()
    {
        const float probe = 8f, probeH = probe * probe / TwoG;
        Console.WriteLine("Search (probe 8 m/s straight down; V^2/2g = " + probeH.ToString("0.000") + " m):");
        Solve("CurtainSpeed", x => M.CurtainSpeed = x, () => Run(probe, 32).Crown / probeH, CrownTarget, .2f, .9f);
        // the cover falls as the spacing grows: solve on its reciprocal
        Solve("FlakeSpacing", x => M.FlakeSpacing = 1f / x, () => Run(probe, 32).Cover, CoverTarget, .5f, 3f);
        Solve("JetRatio", x => M.JetRatio = x, () => Run(probe, 32).Jet / probeH, JetTarget, .3f, .9f);
        M.JetCap = Mathf.Sqrt(TwoG * JetTop) / Mathf.Exp(.12f * 1.0f);   // the cap: a strong (+1 sigma) jet at most JetTop
        Console.WriteLine($"  {"JetCap",-16} = {M.JetCap:0.000}   (sqrt(2 g {JetTop} m) / e^0.12)");
        var hard = Run(M.MaxV, 32);
        if (hard.Count > Budget)
        {
            float over = hard.Count - Budget;
            float mistAt14 = M.MistBase + M.MistPerV * M.MaxV;
            float k = Mathf.Max(.3f, 1f - over / mistAt14);
            M.MistBase *= k; M.MistPerV *= k;
            Console.WriteLine($"  Mist x {k:0.000} for the budget ({hard.Count:0} > {Budget:0} at {M.MaxV} m/s)");
        }
        Console.WriteLine();
        Console.WriteLine("Numbers:");
        Console.WriteLine($"  CurtainSpeed {M.CurtainSpeed:0.000}  FlakeSpacing {M.FlakeSpacing:0.000}  JetRatio {M.JetRatio:0.000}  JetCap {M.JetCap:0.00}  MistBase {M.MistBase:0.0}  MistPerV {M.MistPerV:0.00}");
        Console.WriteLine();
        Console.WriteLine("   V m/s   crown m  crown/H   cover   jet m   jet/H   count   gone99 s   mist hang s   spray reach m");
        foreach (float v in new[] { 2f, 3f, 4f, 6f, 8f, 10f, 12f, 14f })
        {
            var m = Run(v);
            float h = v * v / TwoG;
            Console.WriteLine($"  {v,5:0.0}   {m.Crown,6:0.00}   {m.Crown / h,6:0.000}   {m.Cover,5:0.00}   {m.Jet,5:0.00}   {(m.Jet > 0 ? m.Jet / h : 0f),5:0.000}   {m.Count,5:0}   {m.Gone99,7:0.00}   {m.MistHang,9:0.00}   {m.SprayReach,10:0.00}");
        }
    }
}
