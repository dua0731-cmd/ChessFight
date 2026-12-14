using System.Collections.Generic;

namespace ChessFight.PawnRush
{
    // V1 the forecourt, the coin field and the gem pendulums, J1 (rv-front, seoungtest; ArtSource/PawnRush/RoyalVaultModels/
    // rv_v1_coins_model.py, rv_v1_forecourt_model.py, rv_v1_j1_model.py -> rv_v1_export.py; sheets RV_A01, RV_A02, RV_A10).
    //   Models/Coins/rv_coin_field         section frame: the eight fixed stacks (rows 1-4) with their deep columns, the six
    //                                      pistons' static sleeves, the three gem gantries. Covers those grey boxes (a
    //                                      stack's ridges and column with it). Replaces V0's test row (.Common.cs, gone).
    //   Models/Coins/rv_coin_piston_<W5..E7>  on each "RV coin piston <lane><row>" root (it rides the piston): the cap's
    //                                      two coins and the rod; covers the root's own stack, ridges and rod.
    //   Models/Coins/rv_gem_<name>         on each "RV gem <name>" root (it swings with it): stone, setting, hook, chain,
    //                                      eye, hub; covers the root's pieces (the shaft too: the chain runs up it).
    //   Models/Coins/rv_forecourt          section frame: entrance frame, sill, floor, carpet (no crown - the user, 11-30),
    //                                      balustrade with posts and lanterns, piers. The entrance lintel stays drawn (the
    //                                      wall over the door; the frame stands on it). rv_forecourt_lamps.txt: V10's lights.
    //   Models/Coins/rv_j1                 section frame: J1's slab, balustrade, inlaid circle (a star, no crown), piers.
    // Every Cue ... (the take-off and landing lips, J1's lamps, the coin rims and rings) stays drawn: Cover skips them.
    public sealed partial class RoyalVaultDressing
    {
        static readonly Hang[] Coins = CoinsHangs();

        static Hang[] CoinsHangs()
        {
            // Local, not a static field: static fields initialise in text order, and Coins (above) runs this first.
            string[] GemNames = { "ruby", "emerald", "diamond" };
            var list = new List<Hang>();
            var field = new List<string>();
            foreach (var lane in new[] { "W", "E" })
            {
                for (int row = 1; row <= 4; row++) field.Add("RV coin stack " + lane + row + "*");   // stack, ridges, column
                for (int row = 5; row <= 7; row++) field.Add("RV coin piston " + lane + row + " sleeve");
            }
            foreach (var g in GemNames)
            {
                field.Add("RV gem " + g + " gantry*");
            }
            list.Add(new Hang { zone = "Coins", model = "rv_coin_field", covers = field.ToArray() });

            foreach (var lane in new[] { "W", "E" })
                for (int row = 5; row <= 7; row++)
                {
                    string root = "RV coin piston " + lane + row;
                    list.Add(new Hang
                    {
                        zone = "Coins", model = "rv_coin_piston_" + lane + row, on = root, under = root,
                        covers = new[] { "RV coin stack " + lane + row, root + " ridge", root + " rod" },
                    });
                }

            foreach (var g in GemNames)
            {
                string root = "RV gem " + g;
                list.Add(new Hang
                {
                    zone = "Coins", model = "rv_gem_" + g, on = root, under = root,
                    covers = new[] { "RV gem stone", "RV gem setting", "RV gem shaft", "RV gem hub", "RV gem eye*", "RV gem hook*", "RV gem chain link" },
                });
            }

            list.Add(new Hang
            {
                zone = "Coins", model = "rv_forecourt",
                covers = new[] { "RV entrance sill", "RV forecourt", "RV forecourt carpet*", "RV forecourt baluster*", "RV rail forecourt*", "RV pier forecourt" },
            });
            list.Add(new Hang
            {
                zone = "Coins", model = "rv_j1",
                covers = new[] { "RV J1", "RV J1 crown circle*", "RV rail J1*", "RV pier J1" },
            });
            return list.ToArray();
        }
    }
}
