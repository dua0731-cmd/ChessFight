namespace ChessFight.PawnRush
{
    // The entry (R1120 step 5's trial piece, 2026-12-21): the cut's two walls with their gold-ball piers, the gate's walls
    // and the round arch over the 12 m opening (the user: "시트 처럼 아치로 만들어"), from sheet IP_A01 and the exact concept
    // IPX_01 (ArtSource/PawnRush/RoyalIcePondModels/ip_entry.py). Nothing of it moves: it hangs on the builder's frame. The
    // arch springs 4 m over the floor where the grey "IP gate arch" begins, so nothing of it comes lower over the way; the
    // faces stand 2-10 cm off the grey box (ip_entry.py), the snow at the walls' feet 0.3 m out on the floor (a picture).
    // Not covered yet: the yard's floor, the sled hill and its walk, the chute.
    public sealed partial class RoyalIcePondDressing
    {
        const string Entry = "Entry";

        static readonly Hang[] EntryStatic =
        {
            new Hang { zone = Entry, model = "ip_entry", covers = new[]
            {
                "IP entry yard west wall", "IP entry yard east wall", "IP gate wall (west)", "IP gate wall (east)", "IP gate arch",
            } },
            // 12-26: the walls from the sled hill to the cut's walls (ip_yard_walls.py), of the same stones
            new Hang { zone = Entry, model = "ip_yard_walls", covers = new[]
            {
                "IP yard wall (west)", "IP yard wall (east)", "IP yard wall pier (west)", "IP yard wall pier (east)",
            } },
        };
    }
}
