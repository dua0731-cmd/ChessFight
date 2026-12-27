namespace ChessFight.PawnRush
{
    // Zone 1's entry yard floor (R1120 step 6, 2026-12-21, after the user's "확정, 다음" on the ice band and saws): the
    // exact concept IPX_01's pale pink flags in courses across the yard, the lime bed in their joints and a little snow
    // caught there, out to the bank's coping (ip_yard, the north yard's flags: ip_z3_yard). ArtSource/PawnRush/
    // RoyalIcePondModels/ip_yard.py.
    public sealed partial class RoyalIcePondDressing
    {
        static readonly Hang[] YardStatic =
        {
            new Hang { zone = Entry, model = "ip_yard", covers = new[] { "IP entry yard", "IP entry yard (to the bank's edge)" } },
        };
    }
}
