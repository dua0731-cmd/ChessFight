using System;
using R = ChessFight.Network.RoyalVaultRules;
// The roof drawers' pitch vs the risky time at each speed (C2 geometry), and the share of starts passing all three without a stop.
public static class H6
{
    static void Main()
    {
        foreach (double pitch in new[] { 3.8, 4.2, 4.6, 5.0, 5.4, 6.0, 6.6 })
        {
            var g = H5.C2();
            g.DrawerPitch = pitch;
            string line = $"pitch {pitch}:";
            foreach (double v in new[] { 2.5, 3.1, 3.6 })
            {
                double tot = 0, wd = 0; int n = 0, free = 0;
                for (int k = 0; k < H1.N; k += 2)
                {
                    double t0 = H1.Origin + H1.Step * k;
                    tot += Model.Risky(g, 2.2, 49.3, t0, v, R.Mishap.None, out var p);
                    wd += p.WD; n++;
                    // passes all three from the first line without waiting?
                    double z = R.DrawerZ[0] - R.DrawerLong / 2 - R.BodyHalf - 0.05, t1 = t0;
                    double t2 = Model.ShelfWalk(t1, v, ref z, pitch);
                    if (t2 - t1 <= (z - (R.DrawerZ[0] - R.DrawerLong / 2 - R.BodyHalf - 0.05)) / v + 1e-6) free++;
                }
                line += $"  v{v}: risky {tot / n:F2} roof wait {wd / n:F2} free {100.0 * free / n:F0} %";
            }
            Console.WriteLine(line);
        }
    }
}
