using UnityEngine;

namespace ChessFight.PawnRush.Editor
{
    // Z4's pictures (R1120 step 6, 2026-12-21): -Pick ip_z4. The Christmas market and the festival ground round the bowl,
    // from the ice, the slide tower and the entry, and two close looks at the stalls (from places no one stands: checks only).
    public static partial class RoyalIcePondPlayShots
    {
        static readonly Shot[] Z4Shots =
        {
            S("ip_z4_01_from_the_ice_north_west", "z4", 1.0, V(-10f, 1.7f, 58f), V(-55f, 12f, 105f), 62f),
            S("ip_z4_02_from_the_ice_east", "z4", 1.0, V(20f, 1.7f, 64f), V(70f, 11f, 64f), 62f),
            S("ip_z4_03_from_the_ice_south_west", "z4", 1.0, V(-12f, 1.7f, 70f), V(-55f, 12f, 30f), 62f),
            S("ip_z4_04_from_the_tower_west", "z4", 1.0, V(-2f, 12.5f, 116f), V(-70f, 10f, 80f), 62f),
            S("ip_z4_05_from_the_tower_east", "z4", 1.0, V(2f, 12.5f, 116f), V(70f, 10f, 70f), 62f),
            S("ip_z4_06_from_the_entry_above", "z4", 1.0, V(0f, 17f, -8f), V(0f, 10f, 60f), 62f),
            S("ip_z4_07_stalls_close_west", "z4", 1.0, V(-52f, 15f, 52f), V(-63f, 11.5f, 60f), 55f),
            S("ip_z4_08_stalls_close_east", "z4", 1.0, V(52f, 15f, 72f), V(63f, 11.5f, 64f), 55f),
            // (12-21) the snow drifts against the stalls' backs and clockwise sides, from up the hill behind them
            S("ip_z4_09_stall_backs_drifts", "z4", 1.0, V(-61f, 17.5f, 99f), V(-54.5f, 12.5f, 95f), 55f),
            S("ip_z4_10_gingerbread_back_drifts", "z4", 1.0, V(66.6f, 16.2f, 45.9f), V(62.2f, 12.9f, 50f), 50f),
        };
    }
}
