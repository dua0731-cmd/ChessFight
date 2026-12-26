using UnityEngine;

namespace ChessFight.PawnRush.Editor
{
    // Z1's pictures of the sled hill and the chute (R1120 step 6, 2026-12-21): -Pick sled, or a name's start (ip_s).
    public static partial class RoyalIcePondPlayShots
    {
        static readonly Shot[] SledShots =
        {
            S("ip_s01_walk_from_the_gate", "sled", 1.0, V(0f, 6.1f, -3f), V(0f, 6.3f, 12f), 50f),
            S("ip_s02_hill_from_the_yard", "sled", 1.0, V(7.5f, 6.4f, 1f), V(0f, 6f, 13f), 60f),
            S("ip_s03_down_the_chute", "sled", 1.0, V(0f, 8.3f, 14.6f), V(-1.4f, .5f, 30f), 60f),
            S("ip_s04_chute_from_the_moat", "sled", 1.0, V(-11f, 1.4f, 27f), V(-.6f, 3.5f, 22f), 60f),
            S("ip_s05_hill_from_the_ice", "sled", 1.0, V(-6f, 4f, 40f), V(0f, 5f, 15f), 60f),
            // 12-21 the user's photo of the walk's snow ("사진같이 어색한 부분이 많아"): up the ramp from behind a pawn, and the
            // drifts piled into the corner of the walk's wall and the hill, close
            S("ip_s06_walk_up_close", "sled", 1.0, V(0f, 6.4f, 3.2f), V(0f, 7.2f, 12f), 55f),
            S("ip_s07_corner_drift_close", "sled", 1.0, V(6.4f, 5.7f, 8.6f), V(3f, 4.5f, 11.6f), 50f),
        };
    }
}
