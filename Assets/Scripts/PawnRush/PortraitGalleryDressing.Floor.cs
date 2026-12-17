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
                // the gilt crowns over the six frame doors (on pg-shell's architraves) and the iron hanging rails in the east
                // niches (pg_g1_lintels.py, made new on the user's word 12-13); confirmed by the user 12-13. Pictures only.
                new Hang { zone = "g1", model = "pg_g1_lintels", covers = new[] { "PG store door lintel", "PG hanging place lintel", "PG hanging place bracket" } },
                new Hang { zone = "g1", model = "pg_g1_standing_portraits", covers = new[] { "PG standing portraits", "PG standing portrait", "PG standing portrait frame" } },
                // the unpacked empty frames leaning by the side walls (pg_g1_leaning_frames.py): two pairs of the user's frame
                new Hang { zone = "g1", model = "pg_g1_leaning_frames", covers = new[] { "PG leaning frame" } },
                // G8 (R1094 split, 12-12): the hall's and the foyer's floor (pg_g8_floor.py, PG_A02e - a cream and grey
                // 1 m checker inside a gilt line, a light stone band to the walls, the frames' six doors' floors), flush
                // with the grey floors' tops (y 0); confirmed by the user 12-12. Both keep their colliders.
                new Hang { zone = "G8", model = "pg_g8_floor", covers = new[] { "PG gallery floor", "PG foyer floor" } },
                // the south end wall's two faces round the foyer arch (pg_g8_south_wall.py, the user 12-12: cream stone;
                // PG_A01d's staggered blocks): the gallery face between pg-shell's wainscot and cornice, the foyer face
                // whole; confirmed by the user 12-12. The three grey blocks keep their colliders.
                new Hang { zone = "G8", model = "pg_g8_south_wall", covers = new[] { "PG gallery wall S" } },
                // the sixteen portraits on the long walls (pg_g8_salon.py): the grey ones' places and canvas sizes, the
                // small ones in the A03 moulding frame, the big ones in the user's gilt frame, backs on pg-shell's cloth
                // (x +-9.90); confirmed by the user 12-13. Pictures only (the grey ones have no collider).
                new Hang { zone = "G8", model = "pg_g8_salon", covers = new[] { "PG gallery portrait", "PG gallery portrait frame" } },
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
