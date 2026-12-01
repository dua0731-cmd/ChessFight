using System;
using System.Collections.Generic;
using R = ChessFight.Network.RoyalVaultRules;

// The MEASURE table for a geometry: per J1 arrival and speed, clean risky / clean safe / S-R / risky with one hammer knockdown /
// risky with one drawer sweep (means over 1200 starts 0.1 s apart, the 120 s common period), and the blind runner.
public static class H4
{
    public static readonly (double x, double z, string name)[] Arrivals = { (2.2, 49.3, "coins E (2.2, 49.3)"), (-2.2, 49.3, "coins W (-2.2, 49.3)"), (-19, 53.5, "wing (-19, 53.5)") };
    public static readonly double[] Speeds = { 2.5, 3.1, 3.6 };

    public static void Measure(Geo g, bool blind = true, int stride = 1)
    {
        Console.WriteLine("=== " + g.Name);
        Console.WriteLine("arrival                v    risky   safe    S-R   R+knock S-(R+k)  R+sweep S-(R+s)   [S-R min..max]");
        foreach (var a in Arrivals)
        {
            foreach (double v in Speeds)
            {
                double r = 0, s = 0, kd = 0, sw = 0, lo = double.MaxValue, hi = double.MinValue;
                int n = 0;
                for (int k = 0; k < H1.N; k += stride)
                {
                    double t0 = H1.Origin + H1.Step * k;
                    double rr = Model.Risky(g, a.x, a.z, t0, v, R.Mishap.None, out _), ss = Model.Safe(g, a.x, a.z, t0, v, out _);
                    r += rr; s += ss; n++;
                    kd += Model.Risky(g, a.x, a.z, t0, v, R.Mishap.HammerKnockdown, out _);
                    sw += Model.Risky(g, a.x, a.z, t0, v, R.Mishap.DrawerSweep, out _);
                    lo = Math.Min(lo, ss - rr); hi = Math.Max(hi, ss - rr);
                }
                r /= n; s /= n; kd /= n; sw /= n;
                Console.WriteLine($"{a.name,-22} {v,3}  {r,6:F2} {s,6:F2} {s - r,6:F2}   {kd,6:F2} {s - kd,6:F2}   {sw,6:F2} {s - sw,6:F2}   [{lo,6:F2}..{hi,5:F2}]");
            }
            if (blind)
            {
                double br = 0, bs = 0;
                int n = 0, hd = 0, pu = 0, swp = 0, pd = 0, sl = 0, hdAny = 0, puAny = 0, swAny = 0, pdAny = 0, slAny = 0;
                for (int k = 0; k < H1.N; k += stride)
                {
                    double t0 = H1.Origin + H1.Step * k;
                    br += Blind.Risky(g, a.x, a.z, t0, out var sr);
                    bs += Blind.Safe(g, a.x, a.z, t0, out var ss);
                    n++;
                    hd += sr.HammerDowns; pu += sr.Punches; swp += sr.Sweeps; pd += ss.PressDowns; sl += ss.Slides;
                    if (sr.HammerDowns > 0) hdAny++; if (sr.Punches > 0) puAny++; if (sr.Sweeps > 0) swAny++; if (ss.PressDowns > 0) pdAny++; if (ss.Slides > 0) slAny++;
                }
                br /= n; bs /= n;
                Console.WriteLine($"  blind 2.5: risky {br:F2} safe {bs:F2}  risky - safe {br - bs:F2}  | per run: hammer downs {(double)hd / n:F2} ({100.0 * hdAny / n:F0} %), punches {(double)pu / n:F2} ({100.0 * puAny / n:F0} %), sweeps {(double)swp / n:F2} ({100.0 * swAny / n:F0} %); press downs {(double)pd / n:F2} ({100.0 * pdAny / n:F0} %), slides {(double)sl / n:F2} ({100.0 * slAny / n:F0} %)");
            }
        }
    }

    static void MainH4()
    {
        Measure(new Geo());
    }
}
