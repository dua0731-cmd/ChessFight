namespace ChessFight.PawnRush
{
    // Zone 1's ice band and saws (R1120 step 6, 2026-12-21, after the user's "확정, 다음" on the sled hill): the band with
    // its cuts, a soft frost rim, the saw rails on their ties and the ice-chip heaps (ip_ice, on the frame); a saw cart on
    // each cart (ip_saw_cart: crate, wheels, the blade on its hub - the blade's spin and ice spray are code, later); the
    // cut strip's one-metre slab on every strip piece (ip_saw_strip). ArtSource/PawnRush/RoyalIcePondModels/ip_saws.py.
    public sealed partial class RoyalIcePondDressing
    {
        const string Ice = "Ice";

        static readonly Hang[] IceStatic =
        {
            new Hang { zone = Ice, model = "ip_ice", covers = new[] { "IP ice band", "IP saw rail" } },
            new Hang { zone = Ice, model = "ip_saw_cart", on = "IP saw cart 1", covers = new[] { "IP saw cart body", "IP saw blade" } },
            new Hang { zone = Ice, model = "ip_saw_cart", on = "IP saw cart 2" },
            new Hang { zone = Ice, model = "ip_saw_strip", on = "IP saw strip ice", covers = new[] { "IP saw strip ice" } },
        };
    }
}
