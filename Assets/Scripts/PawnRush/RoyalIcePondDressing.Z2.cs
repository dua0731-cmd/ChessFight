using System;

namespace ChessFight.PawnRush
{
    // Zone 2, the pond's middle and west (R1120 step 6, 2026-12-21; ArtSource/PawnRush/RoyalIcePondModels/ip_z2_*.py,
    // stills/z2/RESULTS.md). The pavilion island (the user "확정" 12-21): the stone base, the held lattice (posts, rails, X
    // boards cut flush into the frame's corners - "끝에 연결부랑 이어지게 다듬어"), the eave, the snowy shingle roof, the
    // finial and the sweep cart's rail on the builder's frame; the wind vane, the sweep cart and the two paddle wheels ride
    // the objects EaveSnow turns (their FBX written in those objects' frames). The grey pieces keep their colliders. Left
    // grey: the falling snow's curtain (a Unity effect later).
    public sealed partial class RoyalIcePondDressing
    {
        const string Z2 = "Z2";

        static readonly Hang[] Z2Static =
        {
            new Hang { zone = Z2, model = "ip_z2_pavilion", covers = new[]
            {
                "IP pavilion wall (lattice, held)", "IP pavilion roof", "IP pavilion roof's crown", "IP finial", "IP sweep rail",
            } },
            new Hang { zone = Z2, model = "ip_z2_wind_vane", on = "IP wind vane", covers = new[] { "IP wind vane arrow" } },
            // the cart's host and its box picture share the name "IP sweep cart": hang on the first (the host), cover both
            new Hang { zone = Z2, model = "ip_z2_sweep_cart", on = "IP sweep cart", index = 0, covers = new[] { "IP sweep cart" } },
            new Hang { zone = Z2, model = "ip_z2_paddle_wheel", on = "IP paddle wheel", covers = new[] { "IP paddle" } },
            // the skating carousel (the user "확정" 12-21, the drum left iron: "무쇠 그대로 확정"): hub, flange with open
            // sockets, stepped cap, six arms, hangers and gold T handles turn with the frame; a stone collar at the water stays
            new Hang { zone = Z2, model = "ip_z2_carousel", on = "IP carousel (turns)", covers = new[]
            {
                "IP carousel hub", "IP carousel hub's cap", "IP carousel arm", "IP carousel hanger", "IP carousel handle (held)",
            } },
            new Hang { zone = Z2, model = "ip_z2_carousel_base" },
            // the windmill and the skating yard's mast (the user "확정" 12-21): the round stone tower with its south door, the
            // arched windows, the shingle cap and the axle boss on the frame; the four striped sails on the turning sails;
            // the mast with its gold ring and unlit lanterns (its pennant stays: cloth)
            new Hang { zone = Z2, model = "ip_z2_windmill", covers = new[] { "IP windmill", "IP windmill roof" } },
            new Hang { zone = Z2, model = "ip_z2_windmill_sails", on = "IP windmill sails", covers = new[] { "IP windmill sail" } },
            new Hang { zone = Z2, model = "ip_z2_mast", covers = new[] { "IP skating yard mast", "IP skating yard mast's lantern ring" } },
            // the jetty (the user "확정" 12-21): the tongue stays ice (PondIce), frosted at its edges; its gate's posts, beam and
            // brass pole (the pennant stays: cloth)
            new Hang { zone = Z2, model = "ip_z2_jetty", covers = new[]
            {
                "IP jetty", "IP jetty gate's post", "IP jetty gate's beam", "IP jetty gate's pole",
            } },
        };

        // The 17 drifting floes (the user "확정" 12-21): three floes from the sheet (a plain, b cracked across a corner,
        // c frosted) in turn on every "IP floe ice", each FBX written in the floe's own frame so it drifts and tilts with it.
        static readonly Hang[] Z2Floes = FloeHangs();

        static Hang[] FloeHangs()
        {
            var list = new Hang[17];
            for (int i = 0; i < list.Length; i++)
                list[i] = new Hang { zone = Z2, model = "ip_z2_floe_" + "abc"[i % 3], on = "IP floe ice", index = i,
                                     covers = i == 0 ? new[] { "IP floe ice" } : Array.Empty<string>() };
            return list;
        }
    }
}
