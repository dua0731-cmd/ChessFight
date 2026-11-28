using System;
using R = ChessFight.Network.RoyalVaultRules;

// Sensitivity of the risky waits to the spacing between synchronised devices: the landing's depth (hammers 6 s -> climb 4.8 s)
// and the apron (climb 4.8 s -> roof drawers 4.8 s).
static class H3
{
    static void Main()
    {
        var g0 = new Geo();
        g0.WalkX0 += 11; g0.WalkX1 += 11; g0.DropX0 += 11; g0.DropX1 += 11;
        foreach (double extraApron in new[] { -1.0, 0, 0.5, 1, 1.5, 2, 2.5, 3, 4, 5 })
        {
            var g = g0.Clone();
            g.RoofExtraBefore = extraApron;   // metres added to the apron walk (the drawers further from the face)
            string line = $"apron {extraApron,4}:";
            foreach (double v in new[] { 2.5, 3.1, 3.6 })
            {
                double wd = 0, wc = 0, tot = 0;
                int n = 0;
                for (int k = 0; k < H1.N; k += 2)
                {
                    double t0 = H1.Origin + H1.Step * k;
                    tot += Model.Risky(g, 2.2, 49.3, t0, v, R.Mishap.None, out var p);
                    wd += p.WD; wc += p.WC; n++;
                }
                line += $"  v{v}: roof {wd / n:F2} climb {wc / n:F2} total {tot / n:F2}";
            }
            Console.WriteLine(line);
        }
        foreach (double landing in new[] { 4.0, 5, 6, 7, 8 })
        {
            var g = g0.Clone();
            g.LandingDeep = landing;
            string line = $"landing {landing,4}:";
            foreach (double v in new[] { 2.5, 3.1, 3.6 })
            {
                double wd = 0, wc = 0, tot = 0;
                int n = 0;
                for (int k = 0; k < H1.N; k += 2)
                {
                    double t0 = H1.Origin + H1.Step * k;
                    tot += Model.Risky(g, 2.2, 49.3, t0, v, R.Mishap.None, out var p);
                    wd += p.WD; wc += p.WC; n++;
                }
                line += $"  v{v}: roof {wd / n:F2} climb {wc / n:F2} total {tot / n:F2}";
            }
            Console.WriteLine(line);
        }
    }
}
