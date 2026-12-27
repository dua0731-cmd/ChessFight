namespace ChessFight.PawnRush
{
    // Zone 4, the north-east water: the crabs' beach, the crocodiles' pond and its C bridge, the waterfall pool's rocks
    // (R1121 step 8, 2026-12-21: the user "Unity에 걸기"; rm_z4_pond.py, sheets RM_A05, RM_A07, RM_A02). Section frame, 16 m
    // cells with far halves. The waterfall pool's basin sunk a step under the pit's floor (12-21: its coping, walls and
    // floor). The rocks behind the waterfall (12-22, rm_z4_fallrocks.py) cover nothing: a picture in the gap behind the
    // water, which reads their shape (RoyalMenagerieWaterCourse.cs) and breaks on it. The water and the waterfall are
    // RoyalMenagerieWater's where it runs (the builder's pictures elsewhere).
    public sealed partial class RoyalMenagerieDressing
    {
        static readonly Hang[] PondZone =
        {
            new Hang { zone = "Z4", model = "RM_Z4_Beach", covers = new[] { "RM beach", "RM beach top", "RM beach's rock pile", "RM crab tower" } },
            new Hang { zone = "Z4", model = "RM_Z4_Pond", covers = new[] { "RM pond's bed", "RM pond's bed top", "RM pond's lip" } },
            new Hang { zone = "Z4", model = "RM_Z4_Bridge", covers = new[] { "RM C bridge's deck", "RM C bridge's post", "RM C bridge's pillar" } },
            new Hang { zone = "Z4", model = "RM_Z4_Rocks", covers = new[] { "RM waterfall pool's rocks" } },
            new Hang { zone = "Z4", model = "RM_Z4_FallRocks" },
            new Hang { zone = "Z4", model = "RM_Z4_Basin", covers = new[] { "RM waterfall pool's coping", "RM waterfall pool's wall", "RM waterfall pool's floor" } },
        };
    }
}
