namespace ChessFight.PawnRush
{
    // Zone 6, the birdcage and the forecourt: bars, rings, ribs and crown, the main gate, the floor and its flower beds, the
    // red carpets (R1121 step 8, 2026-12-21: the user "Unity에 걸기"; rm_z6_cage.py, sheets RM_A01, RM_A07, the concept
    // panel). Section frame, 16 m cells with far halves. The see-through bar colliders stay the builder's.
    public sealed partial class RoyalMenagerieDressing
    {
        static readonly Hang[] CageZone =
        {
            new Hang { zone = "Z6", model = "RM_Z6_Cage", covers = new[] { "RM cage bar", "RM cage ring", "RM dome rib", "RM crown" } },
            new Hang { zone = "Z6", model = "RM_Z6_Gate", covers = new[] { "RM gate post", "RM gate arch" } },
            new Hang { zone = "Z6", model = "RM_Z6_Floor", covers = new[] { "RM cage floor", "RM flower bed" } },
            new Hang { zone = "Z6", model = "RM_Z6_Carpets", covers = new[] { "RM carpet", "RM red carpet" } },
        };
    }
}
