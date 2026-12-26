using UnityEngine;

namespace ChessFight.PawnRush.Editor
{
    // Z1's pictures of the entry yard floor (R1120 step 6, 2026-12-21): -Pick yard.
    public static partial class RoyalIcePondPlayShots
    {
        static readonly Shot[] YardShots =
        {
            S("ip_y01_from_the_entry", "yard", 5.0, V(0f, 7f, -4f), V(0f, 5f, 60f), 60f),
            S("ip_y02_floor_close", "yard", 5.0, V(8f, 6f, 1f), V(8f, 4.4f, 9f), 55f),
            S("ip_y03_yard_to_the_bank", "yard", 5.0, V(-12f, 7.2f, 6f), V(6f, 4.4f, 24f), 60f),
            // the floor's edge on the bank wall, looked down on (12-21, the user: "바닥과 벽 사이의 틈이 보여")
            S("ip_y04_entry_edge_down", "yard", 5.0, V(10f, 8.5f, 18.5f), V(10f, 4.4f, 23.5f), 55f),
            S("ip_y05_north_edge_down", "yard", 5.0, V(12f, 8.5f, 109.5f), V(12f, 4.4f, 104.5f), 55f),
            // 12-26 the walls beside the sled hill: as the user's screenshot looks (over the hill to the pond), from the yard, from the ice
            S("ip_yw1_as_the_photo", "yardwalls", 5.0, V(0f, 13f, 6f), V(0f, 4.4f, 22f), 60f),
            S("ip_yw2_west_from_the_yard", "yardwalls", 5.0, V(-5f, 6.4f, 7f), V(-12f, 6f, 18f), 60f),
            S("ip_yw3_east_corner_close", "yardwalls", 5.0, V(14f, 6.6f, 13f), V(18f, 5.6f, 18f), 55f),
            S("ip_yw4_from_the_ice", "yardwalls", 5.0, V(-10f, 3f, 42f), V(-8f, 6f, 18f), 55f),
            S("ip_yw5_from_the_gate", "yardwalls", 5.0, V(0f, 7f, 1f), V(0f, 7f, 40f), 60f),
            // the walk up's foot, looked down on (12-21, the user: "썰매 언덕 구간에도 사이 빈틈이 보여")
            S("ip_y06_ramp_foot_down", "yard", 5.0, V(0f, 8f, 1.5f), V(0f, 4.4f, 5.5f), 55f),
        };
    }
}
