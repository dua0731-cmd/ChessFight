using System;
using R = ChessFight.Network.RoyalVaultRules;
public static class H12
{
    public static Geo C4()
    {
        var g = H11.C(11, 48.7, 113.3);
        g.Name = "C4 proposal: risky column x -5..5 (walkway -3..3), J1 to x 10, bridge x 10..16 z 48.7..51.7, court/strip x 16..24, stair 2 x 19.7..25.7, east gallery to z 113, no CP4";
        return g;
    }
    static void Main()
    {
        var g0 = new Geo();
        var g = C4();
        H4.Measure(g0, true, 1);
        H4.Measure(g, true, 1);
        SprintModel.Table(g0);
        SprintModel.Table(g);
        // Per-group deltas (C4 - R841) for the course estimate.
        Console.WriteLine("--- deltas C4 - R841 (s), per arrival: Jumper 2.5 ideal risky/safe | Run blind risky/safe | Sprint stamina(2.4 at J1) risky/safe");
        double sum = 0; int cnt = 0;
        foreach (var a in H4.Arrivals)
        {
            double jr0 = 0, js0 = 0, jr = 0, js = 0, br0 = 0, bs0 = 0, br = 0, bs = 0, sr0 = 0, ss0 = 0, sr = 0, ss = 0;
            int n = 0;
            for (int k = 0; k < H1.N; k += 4)
            {
                double t0 = H1.Origin + H1.Step * k;
                jr0 += Model.Risky(g0, a.x, a.z, t0, 2.5, R.Mishap.None, out _); js0 += Model.Safe(g0, a.x, a.z, t0, 2.5, out _);
                jr += Model.Risky(g, a.x, a.z, t0, 2.5, R.Mishap.None, out _); js += Model.Safe(g, a.x, a.z, t0, 2.5, out _);
                br0 += Blind.Risky(g0, a.x, a.z, t0, out _); bs0 += Blind.Safe(g0, a.x, a.z, t0, out _);
                br += Blind.Risky(g, a.x, a.z, t0, out _); bs += Blind.Safe(g, a.x, a.z, t0, out _);
                sr0 += SprintModel.Risky(g0, a.x, a.z, t0, 2.4); ss0 += SprintModel.Safe(g0, a.x, a.z, t0, 2.4);
                sr += SprintModel.Risky(g, a.x, a.z, t0, 2.4); ss += SprintModel.Safe(g, a.x, a.z, t0, 2.4);
                n++;
            }
            double[] d = { (jr - jr0) / n, (js - js0) / n, (br - br0) / n, (bs - bs0) / n, (sr - sr0) / n, (ss - ss0) / n };
            foreach (var x in d) { sum += x; cnt++; }
            Console.WriteLine($"  {a.name,-22} Jumper {d[0],6:F2} {d[1],6:F2} | Run {d[2],6:F2} {d[3],6:F2} | Sprint {d[4],6:F2} {d[5],6:F2}   (R841 sprint risky {sr0 / n:F2} -> {sr / n:F2})");
        }
        Console.WriteLine($"  mean over the 18 groups: {sum / cnt:F2} s");
    }
}
