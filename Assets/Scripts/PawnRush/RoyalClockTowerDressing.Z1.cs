namespace ChessFight.PawnRush
{
    // Z1, the tower's shell (ct-shell, R1098, 2026-12-14): the four walls outside and in, the top (battlements, the four
    // corner piers, the louvre window's bay, the way out over XII), the two bell roofs with their spires, the well's kerbs
    // and the walks' rails by the roofs, and the clock yard (ArtSource/PawnRush/RoyalClockTowerModels/ct_z1_*.py, lightened
    // as ct_z1_all_lite.blend and written by ct_z1_export.py). Nothing of Z1 moves: every model hangs on Content in the
    // builder's frame. The modelled walls are thicker than the grey 0.5 m outward only (the colliders stay the builder's).
    // Not covered: the top's walks and row beams, the net and its ropes, the louvres' bracket (Z3), the floors, stairs and
    // machines inside (Z2), the people.
    public sealed partial class RoyalClockTowerDressing
    {
        const string Z1 = "Z1";

        static readonly Hang[] Z1Static =
        {
            // the walls: the outside model covers them (the inside model is their other face)
            new Hang { zone = Z1, model = "ct_z1_walls_outside", covers = new[]
            {
                "CT tower west wall", "CT tower east wall", "CT tower south wall*", "CT tower north wall*",
            } },
            new Hang { zone = Z1, model = "ct_z1_walls_inside" },
            new Hang { zone = Z1, model = "ct_z1_top", covers = new[]
            {
                // (12-19) the sill's * takes its teal top picture too ("... sill top", Mass): it showed through the way up
                "CT louvre window's sill*", "CT sill's outer kerb", "CT sill's west cheek", "CT sill's east cheek",
                "CT window bay's corbel",
            } },
            new Hang { zone = Z1, model = "ct_z1_roofs", covers = new[]
            {
                "CT bell roof*", "CT bell well's kerb", "CT south walk's rail by the roof", "CT north walk's rail by the roof",
            } },
            new Hang { zone = Z1, model = "ct_z1_yard", covers = new[]
            {
                "CT clock yard", "CT tower door's sill", "CT yard wall*", "CT yard gate wall*", "CT yard carpet",
            } },
        };
    }
}
