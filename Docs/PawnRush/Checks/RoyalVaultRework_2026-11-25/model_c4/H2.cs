using System;
using System.Collections.Generic;
using R = ChessFight.Network.RoyalVaultRules;

// Scenario sweep: compact S-R tables for candidate geometries.
static class H2
{
    static readonly (double x, double z, string name)[] Arrivals = H1.Arrivals;
    static readonly double[] Speeds = { 2.5, 3.1, 3.6 };

    public static void Table(Geo g)
    {
        string head = $"{g.Name,-38}";
        foreach (double v in Speeds) head += $"   v{v}: S-R  knock sweep";
        Console.WriteLine(head);
        foreach (var a in Arrivals)
        {
            string line = $"  {a.name,-36}";
            foreach (double v in Speeds)
            {
                double r = 0, s = 0, kd = 0, sw = 0;
                for (int k = 0; k < H1.N; k += 2)
                {
                    double t0 = H1.Origin + H1.Step * k;
                    r += Model.Risky(g, a.x, a.z, t0, v, R.Mishap.None, out _);
                    s += Model.Safe(g, a.x, a.z, t0, v, out _);
                    kd += Model.Risky(g, a.x, a.z, t0, v, R.Mishap.HammerKnockdown, out _);
                    sw += Model.Risky(g, a.x, a.z, t0, v, R.Mishap.DrawerSweep, out _);
                }
                int n = H1.N / 2;
                r /= n; s /= n; kd /= n; sw /= n;
                line += $"   {s - r,9:F2} {kd - r,5:F2} {sw - r,5:F2}";
            }
            Console.WriteLine(line);
        }
    }

    static void MainH2(string[] args)
    {
        var g0 = new Geo();
        Table(g0);
        foreach (double dx in new[] { 6.0, 10.0, 12.0, 16.0 })
        {
            var g = g0.Clone();
            g.Name = "risky column east " + dx;
            g.WalkX0 += dx; g.WalkX1 += dx; g.DropX0 += dx; g.DropX1 += dx;
            Table(g);
        }
        foreach (double extra in new[] { 10.0, 20.0, 30.0 })
        {
            var g = g0.Clone();
            g.Name = "safe +" + extra + " m";
            g.SafeExtra = extra;
            Table(g);
        }
    }
}
