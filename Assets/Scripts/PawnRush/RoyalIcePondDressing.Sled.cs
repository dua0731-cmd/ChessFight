namespace ChessFight.PawnRush
{
    // The sled hill and the chute (R1120 step 6, zone Z1, 2026-12-21; the user "확정, 다음" after the bank ring): the walk up
    // as the exact concept IPX_01 draws it (stone slabs between the confirmed stone walls, gold-ball piers at its foot), the
    // wooden deck of sheet IP_A04 with its snow-capped rails and candy poles at the gate, the candy-striped chute on its
    // stringers, the board skirt of the trestle block over the yard and the three A-frame trestles in the moat
    // (ArtSource/PawnRush/RoyalIcePondModels/ip_sled.py). Nothing moves; it hangs on the builder's frame and every grey
    // piece keeps its collider.
    public sealed partial class RoyalIcePondDressing
    {
        const string Sled = "Sled";

        static readonly Hang[] SledStatic =
        {
            new Hang { zone = Sled, model = "ip_sled", covers = new[] { "IP sled hill*", "IP chute*" } },
        };
    }
}
