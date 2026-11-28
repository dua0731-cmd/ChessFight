using System;
using System.Collections.Generic;
using R = ChessFight.Network.RoyalVaultRules;

static class H1
{
    public static readonly (double x, double z, string name)[] Arrivals = { (2.2, 49.3, "coinsE"), (-2.2, 49.3, "coinsW"), (-19, 53.5, "wing") };
    public static readonly double[] Speeds = { 2.5, 3.1, 3.6 };
    // 1200 starts 0.1 s apart over the devices' common period (hammers 6, climb and drawers 4.8, press 5, leaves 8: 120 s), at
    // a Unix-scale origin as the Core tests use.
    public const double Origin = 1762000003.25;
    public const int N = 1200;
    public const double Step = 0.1;

    public static void Report(Geo g)
    {
        Console.WriteLine("=== " + g.Name);
        foreach (var a in Arrivals)
            foreach (double v in Speeds)
            {
                double r = 0, s = 0, kd = 0, sw = 0, minD = double.MaxValue, maxD = double.MinValue;
                Model.Parts pr = default, ps = default;
                double rJ1 = 0, rWalk = 0, rWait = 0, rTer = 0, sJ1 = 0, sWalk = 0, sWait = 0, sBelt = 0, sTer = 0, h1 = 0, h2 = 0, wc = 0, wd = 0, wp = 0, ws = 0;
                for (int k = 0; k < N; k++)
                {
                    double t0 = Origin + Step * k;
                    double rr = Model.Risky(g, a.x, a.z, t0, v, R.Mishap.None, out pr), ss = Model.Safe(g, a.x, a.z, t0, v, out ps);
                    r += rr / N; s += ss / N;
                    kd += Model.Risky(g, a.x, a.z, t0, v, R.Mishap.HammerKnockdown, out _) / N;
                    sw += Model.Risky(g, a.x, a.z, t0, v, R.Mishap.DrawerSweep, out _) / N;
                    minD = Math.Min(minD, ss - rr); maxD = Math.Max(maxD, ss - rr);
                    rJ1 += pr.J1 / N; rWalk += pr.Walk / N; rWait += pr.Wait / N; rTer += pr.Terrace / N;
                    sJ1 += ps.J1 / N; sWalk += ps.Walk / N; sWait += ps.Wait / N; sBelt += ps.Belt / N; sTer += ps.Terrace / N;
                    h1 += pr.WH1 / N; h2 += pr.WH2 / N; wc += pr.WC / N; wd += pr.WD / N; wp += ps.WP / N; ws += ps.WS / N;
                }
                Console.WriteLine($"{a.name,-7} v{v}: risky {r,6:F2} safe {s,6:F2} S-R {s - r,6:F2} [{minD,6:F2}..{maxD,5:F2}]  +knock {kd - r,5:F2} (S-Rk {s - kd,6:F2})  +sweep {sw - r,5:F2} (S-Rs {s - sw,6:F2})");
                Console.WriteLine($"          waits: hammer1 {h1:F2} cell {h2:F2} climb {wc:F2} roof {wd:F2} | press {wp:F2} strip+ {ws:F2}");
                Console.WriteLine($"          risky m: J1 {rJ1,5:F1} walk {rWalk,5:F1} terr {rTer,5:F1} = {rJ1 + rWalk + rTer,5:F1}  waits {rWait,5:F2} climb {R.ClimbSeconds(4, 1):F2}  |  safe m: J1 {sJ1,5:F1} walk {sWalk,5:F1} terr {sTer,5:F1} = {sJ1 + sWalk + sTer,5:F1}  waits {sWait,5:F2} belt {sBelt,5:F2}");
            }
    }

    static void Main()
    {
        var g = new Geo();
        // Check against the Rules' own branch models: the walkway mouth on its middle line to the drop's landing, the bridge's
        // middle to stair 2's top.
        foreach (double v in Speeds)
        {
            double r = 0, s = 0, mr = 0, ms = 0;
            for (int k = 0; k < 200; k++)
            {
                double t0 = .37 * k;
                r += R.ForkTwoRiskySeconds(t0, v) / 200;
                s += R.ForkTwoSafeSeconds(t0, v) / 200;
            }
            Console.WriteLine($"Rules v{v}: risky {r:F2} safe {s:F2}");
        }
        Report(g);
    }
}
