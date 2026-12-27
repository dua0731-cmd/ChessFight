namespace ChessFight.PawnRush
{
    // The bank (R1120 step 6, zone Z1, 2026-12-21; the user "전체" after the west sample): the stone wall round the pond
    // from the water to the bank's floor with its water-line plinth, coping and white pillow snow, the gold-ball piers
    // (standing 0.8 m over the floor only where the snow slope rises behind; pilasters under the coping where the way
    // walks on the bank: the entry yard, the north yard, the east bank's strip), and the snow slopes' faces - the 26-degree
    // ones over the wall, the east bank's behind its strip, the ice house's 35-degree drift
    // (ArtSource/PawnRush/RoyalIcePondModels/ip_bank.py). Nothing moves; it hangs on the builder's frame and the grey
    // pieces keep their colliders. The ice house's own pond wall above the coping is Z3's.
    public sealed partial class RoyalIcePondDressing
    {
        const string Bank = "Bank";

        static readonly Hang[] BankStatic =
        {
            new Hang { zone = Bank, model = "ip_bank", covers = new[]
            {
                "IP bank wall", "IP snow slope", "IP snow slope (east bank)", "IP ice house drift",
            } },
        };
    }
}
