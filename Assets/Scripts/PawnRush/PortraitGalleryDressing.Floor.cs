using System.Collections.Generic;

namespace ChessFight.PawnRush
{
    // pg-floor's zones (2026-12-11/12, ArtSource/PawnRush/PortraitGalleryModels/PLAN.md): the G0 test piece - the
    // workshop's picture crates (pg_g0_crates.py, all 28 in one model in the section's frame) and the carried frames
    // (pg_g1_carried_frame.py, the user's Tripo A05 frame with two knight workers, one model hung on each of the nine
    // movers). Both were compared with their PG_A04 / PG_A05 sheet cells and confirmed by the user one by one.
    public sealed partial class PortraitGalleryDressing
    {
        static readonly Hang[] FloorG0 = BuildG0();

        static Hang[] BuildG0()
        {
            var list = new List<Hang>
            {
                new Hang { zone = "g0", model = "pg_g0_crates", covers = new[] { "PG picture crate", "PG crate strap" } },
                // the foyer (pg_g1_foyer.py): the arch round the south wall's hole (the user's Tripo arch's
                // proportions, built clean), its gilt fleur, its tympanum, the foyer's two cloth walls and its carpet, one model in the section's frame (the south wall is pg-top's)
                new Hang { zone = "g1", model = "pg_g1_foyer", covers = new[] { "PG foyer wall W", "PG foyer wall E", "PG foyer carpet" } },
                // the shavings piles (pg_g1_shavings.py): six, against the first row's south and the last row's north
                // faces, off the route; the grey box has none, so nothing is covered (decoration only, no collider)
                new Hang { zone = "g1", model = "pg_g1_shavings" },
                // the big standing portraits (pg_g1_standing_portraits.py): the user's gilt frame at 7 m on walnut easels,
                // three landscapes of the canvas atlas; the block keeps its collider
                new Hang { zone = "g1", model = "pg_g1_standing_portraits", covers = new[] { "PG standing portraits", "PG standing portrait", "PG standing portrait frame" } },
                // the unpacked empty frames leaning by the side walls (pg_g1_leaning_frames.py): two pairs of the user's frame
                new Hang { zone = "g1", model = "pg_g1_leaning_frames", covers = new[] { "PG leaning frame" } },
            };
            for (int l = 1; l <= 3; l++)
                for (int j = 1; j <= 3; j++)
                {
                    string root = "PG carried frame " + l + "-" + j;
                    list.Add(new Hang
                    {
                        zone = "g1", model = "pg_carried_frame", on = root, under = root,
                        covers = new[] { "PG frame bottom bar", "PG frame top bar", "PG frame post", "PG frame worker",
                                         "PG frame worker head", "PG frame carving" },
                    });
                }
            return list.ToArray();
        }
    }
}
