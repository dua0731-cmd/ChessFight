namespace ChessFight.PawnRush
{
    // Zone 2, the elephants' board and the wall elephant (R1121 map production step 8, 2026-12-21: the user "Unity에 걸기"
    // after the lightening and LOD; ArtSource/PawnRush/RoyalMenagerieModels/rm_z2_elephants.py, sheets RM_A04 and RM_A01).
    // All in the section's frame, cut in 16 m cells with far halves (rm_export.py, RoyalMenagerieDressing.Lod.cs). Pictures
    // only: the board's squares, the fence's bars and the net keep their colliders. The elephants come from the user's
    // Tripo later. (File named .Z2Elephants, not .Z2: PITFALLS 156.)
    public sealed partial class RoyalMenagerieDressing
    {
        static readonly Hang[] ElephantZone =
        {
            new Hang { zone = "Z2", model = "RM_Z2_Board", covers = new[] { "RM chess board (pictures)" } },
            new Hang { zone = "Z2", model = "RM_Z2_Fence", covers = new[] { "RM paddock fence (bars)" } },
            new Hang { zone = "Z2", model = "RM_Z2_Gates", covers = new[] { "RM paddock gates (pictures)", "RM pit gate (pictures)" } },
            new Hang { zone = "Z2", model = "RM_Z2_HayRack", covers = new[] { "RM hay rack (pictures)" } },
            new Hang { zone = "Z2", model = "RM_Z2_Net", covers = new[] { "RM net's rope", "RM wall elephant's saddle net (held)", "RM wall elephant's saddle net's end" } },
            // 12-28 (the user): five thick ropes where the knotted net was, and a cloth over the red box (.WallSaddle.cs)
            new Hang { zone = "Z2", model = "RM_Z2_Saddle", covers = new[] { "RM wall elephant's saddle" } },
        };
    }
}
