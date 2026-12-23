using UnityEngine;

namespace ChessFight.PawnRush.Editor
{
    // Z2's pictures (R1120 step 6, 2026-12-21): -ipShots z2, or a name's start (ip_z2_p: the pavilion, ip_z2_c: the carousel, ip_z2_w: the windmill and the mast, ip_z2_f: the floes and the jetty).
    public static partial class RoyalIcePondPlayShots
    {
        static readonly Shot[] Z2Shots =
        {
            S("ip_z2_p01_pavilion_from_the_jetty", "z2 pavilion", 1.0, V(-1.4f, 3f, 79.9f), V(0f, 2f, 64f), 55f),
            S("ip_z2_p02_pavilion_from_the_north", "z2 pavilion", 1.0, V(3f, 3.6f, 77f), V(0f, 1.5f, 64f), 55f),
            S("ip_z2_p03_lattice_close", "z2 pavilion", 1.0, V(-1.56f, 1.8f, 72.05f), V(-0.95f, 1.8f, 68.91f), 50f),
            S("ip_z2_p04_roof_and_cart", "z2 pavilion", 1.0, V(-4.1f, 9f, 52.7f), V(0f, 3.4f, 64f), 50f),
            S("ip_z2_p05_pavilion_from_the_skating_yard", "z2 pavilion", 1.0, V(-20.8f, 1.7f, 76f), V(0f, 2f, 64f), 50f),
            S("ip_z2_c01_carousel_from_the_band", "z2 carousel", 1.0, V(-15f, 3.4f, 56.5f), V(-29.5f, 2f, 65f), 50f),
            S("ip_z2_c02_hub_close", "z2 carousel", 1.0, V(-24.2f, 5.6f, 59.8f), V(-27.5f, 2.7f, 64f), 50f),
            S("ip_z2_c03_handle_in_the_lane", "z2 carousel", 3.0, V(-27.5f, 1.8f, 57.5f), V(-27.5f, 1.6f, 66f), 55f),
            S("ip_z2_w01_windmill_from_the_lane", "z2 windmill", 1.0, V(-30f, 4f, 58f), V(-48.5f, 11f, 64f), 50f),
            S("ip_z2_w02_windmill_sails_close", "z2 windmill", 2.0, V(-41f, 12.6f, 62.2f), V(-46.7f, 12.2f, 64f), 55f),
            S("ip_z2_w03_windmill_door", "z2 windmill", 1.0, V(-47.5f, 9.2f, 56.5f), V(-48.5f, 8.6f, 64f), 55f),
            S("ip_z2_w04_mast", "z2 windmill", 1.0, V(-28f, 3f, 57f), V(-36.5f, 4.6f, 64.5f), 50f),
            S("ip_z2_w05_foot_drift", "z2 windmill", 1.0, V(-54.5f, 12.6f, 67.5f), V(-49.7f, 8.1f, 64f), 50f),
            S("ip_z2_f01_floes_from_the_jetty", "z2 floes", 1.0, V(-1.2f, 2.4f, 82f), V(0f, 0f, 70f), 55f),
            S("ip_z2_f02_floes_close", "z2 floes", 4.0, V(9f, 2.2f, 56f), V(4f, 0f, 61f), 55f),
            S("ip_z2_f03_jetty_gate", "z2 floes", 1.0, V(-2.6f, 3.4f, 94.6f), V(-1.6f, 2.6f, 81.9f), 50f),
        };
    }
}
