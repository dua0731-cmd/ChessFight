using System;
using R = ChessFight.Network.RoyalVaultRules;
public static class H7
{
    public static Geo C3()
    {
        var g = H5.C2();
        g.SafeViaX = 20.0; g.SafeViaZ = 113.3;   // stair 2 onto an east gallery x 19.7..25.7 to z 113, then the terrace's north band
        g.SweepToCP3 = true;
        g.Name = "C3 = C2 + L terrace (east gallery to z 113) + sweep respawns at CP3";
        return g;
    }
    static void Main()
    {
        var c2l = H5.C2(); c2l.SafeViaX = 20.0; c2l.SafeViaZ = 113.3; c2l.Name = "C2 + L terrace";
        H4.Measure(c2l, false, 2);
        H4.Measure(C3(), true, 2);
        foreach (double x in new[] { 8.0, 16.0 })
        {
            var g = C3(); g.SafeExtra = x; g.Name = "C3 + hypothetical " + x + " m more safe walk";
            H4.Measure(g, false, 2);
        }
    }
}
