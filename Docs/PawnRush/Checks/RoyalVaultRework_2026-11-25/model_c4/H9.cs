using System;
using R = ChessFight.Network.RoyalVaultRules;
public static class H9
{
    static void Main()
    {
        H4.Measure(new Geo(), true, 1);
        var r841cp3 = new Geo { SweepToCP3 = true, Name = "R841 + sweep respawns at CP3" };
        H4.Measure(r841cp3, true, 2);
        H4.Measure(H5.C1(), true, 2);
        H4.Measure(H7.C3(), true, 1);
    }
}
