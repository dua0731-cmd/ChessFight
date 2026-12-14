namespace ChessFight.PawnRush
{
    // V5 the roof: drawers and wind (rv-middle, seoungtest; ArtSource/PawnRush/RoyalVaultModels/rv_v5_roof_model.py,
    // sheet RV_A06).
    //   Models/Roof/rv_roof_cabinets    the three walnut cabinets on their plinths (section frame) over every
    //                                   "RV roof cabinet n ..." piece (body, plinth, frame, false drawer, knob, cornice).
    //   Models/Roof/rv_roof_drawer_w/_e a roof drawer in its VaultMover root's frame, hung on "RV roof drawer 1" and "3"
    //                                   (west) and "2" (east). Their box is blanked (VaultMover switches its renderer on
    //                                   while it moves), the handle box covered. "Cue roof drawer face n" stays on the
    //                                   face: the model keeps only a low gold border round it.
    //   Models/Roof/rv_roof_wind_walls  the two wind walls with their vents, housings and plinths (section frame) over
    //                                   "RV wind wall n ..." (the nozzle rings too). The jets' lamps and streaks stay.
    //   Models/Roof/rv_roof_floors      the apron's and the walk's marble, the walk's north face, the vault block's long
    //                                   sides, and every roof rail (joints, apron) over their grey boxes and caps.
    public sealed partial class RoyalVaultDressing
    {
        static readonly Hang[] Roof =
        {
            new Hang { zone = "Roof", model = "rv_roof_cabinets", covers = new[] { "RV roof cabinet *" } },
            new Hang { zone = "Roof", model = "rv_roof_drawer_w", on = "RV roof drawer 1", under = "RV roof drawer 1",
                       blank = new[] { RoyalVaultBuilder.Names.RoofDrawerBox }, covers = new[] { "RV roof drawer handle" } },
            new Hang { zone = "Roof", model = "rv_roof_drawer_e", on = "RV roof drawer 2", under = "RV roof drawer 2",
                       blank = new[] { RoyalVaultBuilder.Names.RoofDrawerBox }, covers = new[] { "RV roof drawer handle" } },
            new Hang { zone = "Roof", model = "rv_roof_drawer_w", on = "RV roof drawer 3", under = "RV roof drawer 3",
                       blank = new[] { RoyalVaultBuilder.Names.RoofDrawerBox }, covers = new[] { "RV roof drawer handle" } },
            new Hang { zone = "Roof", model = "rv_roof_wind_walls", covers = new[] { "RV wind wall *" } },
            new Hang
            {
                zone = "Roof", model = "rv_roof_floors",
                covers = new[] { "RV roof apron", "RV roof walk", "RV rail apron *", "RV rail roof joint *", "RV vault block" },
            },
        };
    }
}
