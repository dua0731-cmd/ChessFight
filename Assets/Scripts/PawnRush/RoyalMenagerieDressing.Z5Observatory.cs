namespace ChessFight.PawnRush
{
    // Zone 5, the north: the orangutans' stepped chess table, the golden pavilion on its round plinth, the bridge out to the
    // north door (R1121 step 8, 2026-12-21: the user "Unity에 걸기"; rm_z5_observatory.py, sheets RM_A06, RM_A02, RM_A01).
    // Section frame, 16 m cells with far halves. The orangutans' palms and arms (RoyalMenagerieHands) stay the builder's.
    public sealed partial class RoyalMenagerieDressing
    {
        static readonly Hang[] ObservatoryZone =
        {
            new Hang { zone = "Z5", model = "RM_Z5_Steps", covers = new[] {
                "RM orangutans' plate", "RM orangutans' plate top", "RM orangutans' step*",
                "RM north tier (under the observatory)", "RM north tier (under the observatory) top" } },
            new Hang { zone = "Z5", model = "RM_Z5_Plinth", covers = new[] { "RM observatory's base", "RM observatory's floor" } },
            new Hang { zone = "Z5", model = "RM_Z5_Pavilion", covers = new[] { "RM the golden pavilion (pictures)" } },
            new Hang { zone = "Z5", model = "RM_Z5_Bridge", covers = new[] {
                "RM observatory bridge", "RM observatory bridge's east railing", "RM observatory bridge's west railing",
                "RM north door's lintel" } },
        };
    }
}
