using System;
using R = ChessFight.Network.RoyalVaultRules;

// Candidate geometries.
public static class H5
{
    // C1: the risky column on the entry-exit line: walkway x -3..3 (behind J1's crown circle), V1/V2 x -5..5, ledge x -5..-1,
    // drop opening x -5..1.
    public static Geo C1()
    {
        var g = new Geo { Name = "C1 risky column on the centre line" };
        double dx = 11;
        g.WalkX0 += dx; g.WalkX1 += dx; g.DropX0 += dx; g.DropX1 += dx;
        return g;
    }

    // C2: C1 + J1 to x 10, bridge x 10..16, court/strip x 16..24, landing 2 x 16..25.7, stair 2 only at the east end.
    public static Geo C2(double stairX0 = 19.7)
    {
        var g = C1();
        g.Name = "C2 = C1 + safe column 2 m east, stair 2 at the east end x " + stairX0 + "..25.7";
        g.BridgeX0 = 10; g.BridgeLen = 6; g.CourtX0 = 16; g.CourtX1 = 24;
        g.StairTopX0 = stairX0; g.StairTopX1 = 25.7;
        return g;
    }

    static void Main(string[] args)
    {
        H4.Measure(new Geo(), false, 2);
        H4.Measure(C1(), false, 2);
        H4.Measure(C2(), false, 2);
        H4.Measure(C2(13.7), false, 2);
        var c3 = C2();
        c3.SweepToCP3 = true;
        c3.Name += " + sweep respawns at CP3";
        H4.Measure(c3, true, 2);
    }
}
