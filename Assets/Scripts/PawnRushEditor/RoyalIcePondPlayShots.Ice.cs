using UnityEngine;

namespace ChessFight.PawnRush.Editor
{
    // Z1's pictures of the ice band and the saws (R1120 step 6, 2026-12-21): -Pick ice, or a name's start (ip_i).
    public static partial class RoyalIcePondPlayShots
    {
        static readonly Shot[] IceShots =
        {
            S("ip_i01_saws_like_ipx03", "ice", 5.0, V(-6.49f, 3.2f, 44.03f), V(-20.84f, .2f, 42.42f), 60f),
            S("ip_i02_cart_close", "ice", 5.0, V(-19.35f, 1.8f, 36.49f), V(-15.25f, .6f, 37.59f), 50f),
            S("ip_i03_band_edge", "ice", 5.0, V(-31.9f, 1.7f, 55.46f), V(-33.87f, 0f, 66.96f), 60f),
            S("ip_i04_strip_open", "ice", 5.0, V(-9f, 3.5f, 48.41f), V(-14f, 0f, 39.75f), 60f),
            // 12-21 the band as polar sea ice (ip_ice_natural): its broken edges low along the outer arc, from the moat on
            // the inner arc, the lane's north edge, and from above the outer moat over the band
            S("ip_i05_outer_edge_low", "ice", 5.0, V(-32.56f, .9f, 82.8f), V(-26.89f, -.25f, 85.77f), 50f),
            S("ip_i06_inner_edge_from_moat", "ice", 5.0, V(-10.71f, .8f, 77.71f), V(-14.85f, -.25f, 77.84f), 55f),
            S("ip_i07_lane_north_edge", "ice", 5.0, V(-19f, 1.3f, 62.5f), V(-30f, -.2f, 69.4f), 55f),
            S("ip_i08_band_from_above", "ice", 5.0, V(-38f, 12f, 40f), V(-26f, -.3f, 62f), 55f),
        };
    }
}
