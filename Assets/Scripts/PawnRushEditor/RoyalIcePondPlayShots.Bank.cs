using UnityEngine;

namespace ChessFight.PawnRush.Editor
{
    // Z1's pictures of the bank (R1120 step 6, 2026-12-21): -ipShots bank, or a name's start (ip_b).
    public static partial class RoyalIcePondPlayShots
    {
        static readonly Shot[] BankShots =
        {
            S("ip_b01_west_bank_from_the_band", "bank", 1.0, V(-14.57f, 2.4f, 40.68f), V(-42.76f, 3f, 59.5f), 60f),
            S("ip_b02_ring_from_the_sled_hill", "bank", 1.0, V(0f, 14f, 8f), V(0f, 2f, 80f), 62f),
            S("ip_b03_north_yard_edge", "bank", 1.0, V(-1.6f, 6.2f, 109.97f), V(20.19f, 4.4f, 101.97f), 60f),
            S("ip_b04_east_strip_and_ice_house", "bank", 1.0, V(46.39f, 6.4f, 67.24f), V(34.47f, 4f, 92.93f), 62f),
            S("ip_b05_wall_close", "bank", 1.0, V(-33.83f, 2.2f, 51.69f), V(-42.06f, 2.6f, 55.06f), 50f),
            // 12-21 the user in Unity: "이런 부분이 아직 비어 보이고 지금 장터 쪽 눈이 떨어지는 구간이 자연스럽지 않아" - the rim's joints:
            // the slopes run round to the walls' backs, wing walls at 8 / 33 / 55 degrees, the brow into the festival ground
            S("ip_b06_rim_entry_west_corner", "bank", 1.0, V(-19.08f, 12.0f, 33.47f), V(-19.48f, 8.0f, 15.79f), 60f),
            S("ip_b07_rim_wing_wall_8", "bank", 1.0, V(45.12f, 6.1f, 75.25f), V(51.49f, 6.5f, 71.24f), 60f),
            S("ip_b08_rim_ice_house_wings", "bank", 1.0, V(25.90f, 12.0f, 89.01f), V(38.84f, 9.0f, 101.51f), 64f),
            S("ip_b09_rim_brow_west", "bank", 1.0, V(-35.71f, 9.0f, 51.00f), V(-48.50f, 10.5f, 36.00f), 60f),
            S("ip_b10_rim_north_yard_west", "bank", 1.0, V(-13.49f, 12.0f, 97.38f), V(-9.73f, 8.0f, 114.06f), 60f),
            S("ip_b11_rim_brow_from_the_market", "bank", 1.0, V(-57.97f, 15.0f, 43.47f), V(-46.19f, 7.0f, 47.64f), 60f),
        };
    }
}
