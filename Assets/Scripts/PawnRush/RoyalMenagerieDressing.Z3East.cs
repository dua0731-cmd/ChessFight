namespace ChessFight.PawnRush
{
    // Zone 3, the east side: the kangaroos' ha-ha, the giraffes' pen, the camel's and the komodo's pens (R1121 step 8,
    // 2026-12-21: the user "Unity에 걸기"; rm_z3_east.py, sheets RM_A02, RM_A06, RM_A01, RM_A04). Section frame, 16 m cells
    // with far halves. RM_Z3_Haha (the ha-ha's sandy floor) covers nothing: it lies on the cage floor, its kill volume stays.
    public sealed partial class RoyalMenagerieDressing
    {
        static readonly Hang[] EastZone =
        {
            new Hang { zone = "Z3", model = "RM_Z3_Tiers", covers = new[] {
                "RM east tier", "RM east tier top", "RM north-east tier", "RM north-east tier top",
                "RM giraffe pen's floor", "RM giraffe pen's floor top", "RM hay store", "RM hay store top" } },
            new Hang { zone = "Z3", model = "RM_Z3_Haha" },
            new Hang { zone = "Z3", model = "RM_Z3_Pens", covers = new[] {
                "RM camel pen bars (bars)", "RM komodo pen bars (bars)", "RM komodo pen's north bars (bars)" } },
            new Hang { zone = "Z3", model = "RM_Z3_Props", covers = new[] { "RM giraffe's rack", "RM giraffe's stand", "RM giraffe's stand post", "RM giraffe's step", "RM ha-ha's sign post" } },
        };
    }
}
