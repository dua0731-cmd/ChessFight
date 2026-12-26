namespace ChessFight.PawnRush
{
    // Zone 3, the pond's east and north (R1120 step 6, 2026-12-21): the slide tower (the user "확정" 12-21) - planked body
    // and exit walkway, the held lattice (every part behind its held face), deck, rails, posts, roof frame, the snowy hip
    // roof and the flag pole (ArtSource/PawnRush/RoyalIcePondModels/ip_z3_tower.py; stills/z3/RESULTS.md). It hangs on the
    // builder's frame; the grey pieces keep their colliders. Left grey: the flag (cloth, Unity code later) and the
    // festival slide's picture (a question to the user).
    public sealed partial class RoyalIcePondDressing
    {
        const string Z3 = "Z3";

        static readonly Hang[] Z3Static =
        {
            new Hang { zone = Z3, model = "ip_z3_tower", covers = new[]
            {
                "IP slide tower (planks, not held)*", "IP tower lattice (held)", "IP exit walkway*", "IP tower rail*", "IP tower post",
                "IP tower roof*", "IP tower flag pole",
            } },
            // The ice house (the user "확정" 12-21, after "시트처럼 다듬어" on A02's ice pen and the straw left on the slabs):
            // its stone, stairs, hatch timbers, tank and ice piles on the frame (ip_z3_icehouse.py). Left grey: the tank's
            // water. (12-22: the straw mats and their two models are gone - the roof's boards and the
            // avalanche's snow lie over the hatch timbers: RoyalIcePondSlide.cs.)
            new Hang { zone = Z3, model = "ip_z3_icehouse", under = "IP ice house", covers = new[]
            {
                "IP ice house pond wall", "IP ice house drift wall", "IP ice house end wall*", "IP ice house tank floor",
                "IP ice block", "IP ice house rib*", "IP ice house side stair", "IP ice house steps (north-west)",
            } },
            // The glazed arch bridge (the user "확정" 12-21): paving, kerbs, the side walls with five arches over the water
            // (ip_z3_bridge.py). Left grey here: the glaze patches (GlazeBridge switches them), the carts and their rails.
            new Hang { zone = Z3, model = "ip_z3_bridge", under = "IP arch bridge", covers = new[] { "IP bridge deck", "IP bridge pier" } },
            // The east bank's way and the north yard (the user "확정" 12-21, ip_z3_yard.py): flagstones from behind Z1's coping,
            // cut round the tower, the bridge's end and the ice house; the yard's three walls with gold-ball piers (the corner
            // pier stands over the 2 m "far wall (west)").
            new Hang { zone = Z3, model = "ip_z3_yard", covers = new[]
            {
                "IP east bank strip", "IP north yard", "IP north yard (to the bank's edge)", "IP north yard west wall",
                "IP north yard east wall", "IP north yard far wall (west)", "IP north yard far wall (east)",
            } },
            // The glaze's tracks on timber brackets off the bridge's two side walls, and its two carts (the user "확정" 12-21; one on
            // each side with an open mouth and a tipping hopper 12-25: ip_z3_glaze.py). The carts ride their groups (GlazeBridge
            // moves them; index 0 is the group, its picture shares the name); their models carry the rails' pitch, their moving
            // parts are level and ride groups of their own. The glaze patches stay as they are.
            new Hang { zone = Z3, model = "ip_z3_glaze_rails", under = "IP glaze (sprinkler and sand cart)", covers = new[] { "IP glaze cart rail" } },
            new Hang { zone = Z3, model = "ip_z3_cart_sprinkler", on = "IP sprinkler cart", index = 0, under = "IP glaze (sprinkler and sand cart)",
                       covers = new[] { "IP sprinkler cart" } },
            new Hang { zone = Z3, model = "ip_z3_cart_sand", on = "IP sand cart", index = 0, under = "IP glaze (sprinkler and sand cart)",
                       covers = new[] { "IP sand cart" } },
            new Hang { zone = Z3, model = "ip_z3_ice_flap", on = "IP sprinkler flap" },
            new Hang { zone = Z3, model = "ip_z3_sand_hopper", on = "IP sand hopper" },
            new Hang { zone = Z3, model = "ip_z3_sand_gate", on = "IP sand gate" },
            new Hang { zone = Z3, model = "ip_z3_sand_load", on = "IP sand load" },
            new Hang { zone = Z3, model = "ip_z3_sand_disc", on = "IP sand disc" },
        };
    }
}
