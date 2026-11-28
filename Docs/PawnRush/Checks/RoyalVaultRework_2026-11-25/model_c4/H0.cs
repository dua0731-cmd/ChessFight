using System;
using R = ChessFight.Network.RoyalVaultRules;

// Step 0: reproduce the orchestrator's numbers with the unchanged Rules (branch-only spans and the J1 + terrace totals).
static class H0
{
    static double Hyp(double a, double b) => Math.Sqrt(a * a + b * b);

    static void Main()
    {
        double[] speeds = { 2.5, 3.1, 3.6 };
        // Branch-only spans, the Core test's starts (origin 0, 0.37 s apart, 200).
        foreach (double v in speeds)
        {
            double r = 0, s = 0, kd = 0, sw = 0;
            int n = 200;
            for (int k = 0; k < n; k++)
            {
                double t0 = .37 * k;
                r += R.ForkTwoRiskySeconds(t0, v) / n;
                s += R.ForkTwoSafeSeconds(t0, v) / n;
                kd += R.ForkTwoRiskySeconds(t0, v, R.Mishap.HammerKnockdown) / n;
                sw += R.ForkTwoRiskySeconds(t0, v, R.Mishap.DrawerSweep) / n;
            }
            Console.WriteLine($"branch v {v}: risky {r:F2} safe {s:F2} safe-risky {s - r:F2} knock {kd:F2} (+{kd - r:F2}) sweep {sw:F2} (+{sw - r:F2})");
        }
        // Totals as the orchestrator counted them: straight from the arrival to (-11, 58.7) / (8, 52.2), the branch, then from
        // the risky drop landing (-13, 109 + v fall) / the safe stair top (16.7, 101) straight to the target.
        double fall = R.FallSeconds(R.RoofHigh - R.Terrace);
        foreach (var target in new[] { 115.0, 121.0 })
            foreach (var a in new[] { (2.2, 49.3, "coins E"), (-2.2, 49.3, "coins W"), (-4.0, 53.7, "J1 mid"), (-19.0, 53.5, "wing") })
            {
                string line = $"to z {target} from {a.Item3}:";
                foreach (double v in speeds)
                {
                    double r = 0, s = 0;
                    int n = 200;
                    for (int k = 0; k < n; k++)
                    {
                        double t0 = .37 * k;
                        r += R.ForkTwoRiskySeconds(t0, v) / n;
                        s += R.ForkTwoSafeSeconds(t0, v) / n;
                    }
                    double jr = Hyp(a.Item1 + 11, a.Item2 - 58.7), js = Hyp(a.Item1 - 8, a.Item2 - 52.2);
                    double er = Hyp(13, target - (109 + v * fall)), es = Hyp(16.7, target - 101);
                    double R_ = jr / v + r + er / v, S_ = js / v + s + es / v;
                    line += $"  v{v}: R {R_:F2} S {S_:F2} S-R {S_ - R_:F2}";
                }
                Console.WriteLine(line);
            }
    }
}
