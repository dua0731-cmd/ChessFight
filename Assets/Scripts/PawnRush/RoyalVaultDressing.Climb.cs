using System.Collections.Generic;
using R = ChessFight.Network.RoyalVaultRules;

namespace ChessFight.PawnRush
{
    // V4 the climb face (rv-middle, seoungtest; ArtSource/PawnRush/RoyalVaultModels/rv_v4_climb_model.py, sheet RV_A05).
    //   Models/Climb/rv_drawer        one drawer in its VaultMover root's frame, hung on each of the 35
    //                                 "RV face drawer f-r" roots (it slides with them). Their front ("Climb drawer f-r", the
    //                                 one climbable face) and body are blanked - VaultMover switches their renderers on while
    //                                 moving, so they lose their mesh instead - and the handle box is covered. The cell lamp
    //                                 ("Cue face drawer f-r") stays: the model's frame stands under it.
    //   Models/Climb/rv_climb_face    the cheeks as marble pilasters and the vault block's showing faces' panels (section
    //                                 frame). The cheeks are covered; the vault block stays drawn where no panel stands
    //                                 (the roof devices of V5 dress the rest of it).
    //   Models/Climb/rv_apron_frieze  the crown frieze on the apron's west and east rails' outer faces (section frame).
    public sealed partial class RoyalVaultDressing
    {
        static readonly Hang[] Climb = ClimbHangs();

        static Hang[] ClimbHangs()
        {
            var list = new List<Hang>();
            for (int f = 0; f < R.ClimbFiles; f++)
                for (int r = 0; r < R.ClimbRows; r++)
                {
                    string root = RoyalVaultBuilder.Names.ClimbDrawer(f, r);
                    list.Add(new Hang
                    {
                        zone = "Climb", model = "rv_drawer", on = root, under = root,
                        blank = new[] { RoyalVaultBuilder.Names.ClimbDrawerFront(f, r), RoyalVaultBuilder.Names.ClimbDrawerBody(f, r) },
                        covers = new[] { RoyalVaultBuilder.Names.ClimbDrawerHandle },
                    });
                }
            list.Add(new Hang { zone = "Climb", model = "rv_climb_face", covers = new[] { "RV climb face cheek W", "RV climb face cheek E" } });
            list.Add(new Hang { zone = "Climb", model = "rv_apron_frieze" });
            return list.ToArray();
        }
    }
}
