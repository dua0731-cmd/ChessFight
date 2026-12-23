using UnityEngine;

namespace ChessFight.PawnRush.Editor
{
    // Z3's pictures (R1120 step 6, 2026-12-21): -ipShots z3, or a name's start (ip_z3_t: the slide tower, ip_z3_i: the ice house, ip_z3_b: the bridge, ip_z3_g: the glaze carts and rails, ip_z3_y: the east bank way and the north yard).
    public static partial class RoyalIcePondPlayShots
    {
        static readonly Shot[] Z3Shots =
        {
            S("ip_z3_t01_tower_lattice_from_the_yard", "z3 tower", 1.0, V(4.2f, 6.6f, 99f), V(2.2f, 10.2f, 116f), 62f),
            S("ip_z3_t02_tower_from_the_east_bank", "z3 tower", 1.0, V(24f, 12f, 90f), V(0f, 10f, 118f), 55f),
            S("ip_z3_t03_lattice_close", "z3 tower", 1.0, V(3.5f, 6.6f, 104.5f), V(3.5f, 6.6f, 110f), 55f),
            S("ip_z3_t04_deck_to_the_exit", "z3 tower", 1.0, V(-3f, 10.6f, 111f), V(0f, 9f, 132f), 62f),
            S("ip_z3_t05_tower_from_the_entry", "z3 tower", 1.0, V(0f, 7f, -4f), V(0f, 12f, 116f), 40f),
            S("ip_z3_i01_ice_house_roof", "z3 ice house", 1.0, V(33.22f, 11f, 82.44f), V(33.45f, 6.6f, 96.3f), 62f),
            S("ip_z3_i02_ice_house_pond_face", "z3 ice house", 1.0, V(22.29f, 3f, 84.07f), V(30.93f, 5f, 93.87f), 50f),
            S("ip_z3_i03_ice_house_side_stair", "z3 ice house", 1.0, V(36.53f, 6.6f, 80.29f), V(39.63f, 5.4f, 88.32f), 55f),
            S("ip_z3_i04_ice_house_steps_down", "z3 ice house", 1.0, V(18.56f, 7.6f, 98.87f), V(25.69f, 5.2f, 102.76f), 55f),
            S("ip_z3_i05_on_the_mats", "z3 ice house", 1.0, V(38.23f, 8.2f, 87.74f), V(35.45f, 6.6f, 94.86f), 60f),
            S("ip_z3_b01_glazed_bridge", "z3 bridge", 1.0, V(7.79f, 8f, 68.5f), V(21.35f, 4f, 69.32f), 62f),
            S("ip_z3_b02_bridge_side", "z3 bridge", 1.0, V(31.51f, 3.5f, 36.82f), V(23.29f, 2.2f, 69.81f), 55f),
            S("ip_z3_b03_bridge_arch", "z3 bridge", 1.0, V(13.82f, 1.2f, 58.17f), V(13.1f, 1.6f, 67.27f), 55f),
            S("ip_z3_b04_bridge_from_the_crown", "z3 bridge", 1.0, V(25.23f, 6.9f, 70.29f), V(13.58f, 4f, 67.39f), 58f),
            S("ip_z3_b05_bridge_bank_end", "z3 bridge", 1.0, V(31.54f, 6.5f, 78.05f), V(41.24f, 4.2f, 74.28f), 58f),
            S("ip_z3_g01_carts_on_the_rails", "z3 glaze", 4.5, V(18.04f, 5.96f, 62.73f), V(19.93f, 5.31f, 65.93f), 50f),
            S("ip_z3_g02_rails_from_the_deck", "z3 glaze", 4.5, V(14.26f, 5.38f, 68.79f), V(19.16f, 4.97f, 65.69f), 55f),
            S("ip_z3_g03_track_foot", "z3 glaze", 1.0, V(13.29f, 4.94f, 62.37f), V(16.25f, 4.15f, 64.96f), 55f),
            S("ip_z3_g04_brackets_below", "z3 glaze", 1.0, V(17.34f, 1.55f, 60.59f), V(18.09f, 3.9f, 65.83f), 58f),
            S("ip_z3_g05_carts_at_the_crown", "z3 glaze", 12.0, V(24.3f, 6.43f, 65.32f), V(22.64f, 5.4f, 66.61f), 55f),
            S("ip_z3_g06_barrel_from_below", "z3 glaze", 12.0, V(21.03f, 4.75f, 64.81f), V(21.96f, 6.05f, 66.85f), 50f),
            S("ip_z3_y01_yard_lattice_ipx09", "z3 yard", 1.0, V(8.6f, 6.3f, 104.2f), V(2.6f, 6.4f, 112f), 62f),
            S("ip_z3_y02_yard_and_west_wall", "z3 yard", 1.0, V(22f, 7.5f, 106.5f), V(-8f, 5.5f, 112f), 62f),
            S("ip_z3_y03_far_wall", "z3 yard", 1.0, V(12f, 6.2f, 120.5f), V(17f, 7f, 132f), 58f),
            S("ip_z3_y04_east_way_south", "z3 yard", 1.0, V(45.8f, 6.2f, 72.1f), V(41.06f, 4.6f, 85.8f), 58f),
            S("ip_z3_y05_east_way_north", "z3 yard", 1.0, V(14.37f, 6.2f, 108.2f), V(24.64f, 4.5f, 103.43f), 58f),
            // y02 again 2 s later: the way's chevrons have flowed on 1.8 m (RoyalIcePondWayDecals, the gallery's)
            S("ip_z3_y06_way_flows_on", "z3 yard", 3.0, V(22f, 7.5f, 106.5f), V(-8f, 5.5f, 112f), 62f),
        };
    }
}
