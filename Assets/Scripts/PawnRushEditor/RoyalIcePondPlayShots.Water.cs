using UnityEngine;

namespace ChessFight.PawnRush.Editor
{
    // Z1's pictures of the pond's solved water (R1120 2026-12-21, RoyalIcePondWater): -Pick water, or a name's start (ip_w).
    public static partial class RoyalIcePondPlayShots
    {
        static readonly Shot[] WaterShots =
        {
            S("ip_w01_pond_from_the_sled_hill", "water", 3.0, V(0f, 14f, 8f), V(0f, -.3f, 70f), 62f),
            S("ip_w02_moat_from_the_jetty", "water", 3.0, V(-1.2f, 1.8f, 81f), V(4f, -.3f, 70f), 55f),
            S("ip_w03_moat_low_across", "water", 3.0, V(9f, .9f, 57f), V(-4f, -.3f, 72f), 55f),
            S("ip_w04_strip_channel", "water", 3.0, V(-9f, 2.5f, 48.4f), V(-14f, -.3f, 39.75f), 60f),
            S("ip_w05_band_edge_slush", "water", 3.0, V(-12f, 1.6f, 59f), V(-20f, -.3f, 66f), 55f),
            S("ip_w06_carousel_lane", "water", 3.0, V(-15f, 2.2f, 62f), V(-30f, -.3f, 64f), 60f),
            S("ip_w07_east_water", "water", 3.0, V(30f, 5f, 50f), V(18f, -.3f, 66f), 60f),
        };
    }
}
