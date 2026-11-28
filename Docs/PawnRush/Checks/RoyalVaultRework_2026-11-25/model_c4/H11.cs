using System;
using R = ChessFight.Network.RoyalVaultRules;
public static class H11
{
    public static Geo C(double dx, double bridgeZ0, double viaZ)
    {
        var g = new Geo();
        g.WalkX0 += dx; g.WalkX1 += dx; g.DropX0 += dx; g.DropX1 += dx;
        g.BridgeX0 = 10; g.BridgeLen = 6; g.CourtX0 = 16; g.CourtX1 = 24;
        g.BridgeZ0 = bridgeZ0; g.BridgeZ1 = bridgeZ0 + 3;
        g.StairTopX0 = 19.7; g.StairTopX1 = 25.7;
        g.SafeViaX = 20.0; g.SafeViaZ = viaZ;
        g.SweepToCP3 = true;
        g.Name = $"dx {dx} bridge z {bridgeZ0}..{bridgeZ0 + 3} gallery to z {viaZ - .3}";
        return g;
    }
    static void Main()
    {
        foreach (double dx in new[] { 11.0, 13.0 })
            foreach (double bz in new[] { 50.7, 48.7 })
            {
                var g = C(dx, bz, 113.3);
                H2.Table(g);
            }
    }
}
